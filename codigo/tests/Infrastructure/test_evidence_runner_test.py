import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading
import time
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('runner', ROOT/'scripts/test_evidence_runner.py')
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)

class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='BK400_Runner_')
        self.root = Path(self.temp.name)
        self.evidence = self.root/'evidence'
        self.fixture = self.root/'fixture.py'
    def tearDown(self):
        self.temp.cleanup()
    def item(self, code='print("PASS fixture", flush=True)', timeout=3):
        self.fixture.write_text(code, encoding='utf-8')
        return dict(id='fixture', executable=sys.executable, sha256=runner.digest(sys.executable),
                    arguments=['-u', str(self.fixture)], timeout_seconds=timeout, version='fixture-1',
                    inputs=[dict(path=str(self.fixture), sha256=runner.digest(self.fixture))])
    def test_success_records_hash_version_start_end_and_exit(self):
        result=runner.run_test(self.item(),self.evidence)
        self.assertEqual(('Passed',0,'fixture-1'),(result['status'],result['exit_code'],result['version']))
        events=[json.loads(x) for x in (self.evidence/'events.jsonl').read_text().splitlines()]
        self.assertEqual(['Started','Finished'],[x['kind'] for x in events])
        self.assertEqual(runner.digest(self.evidence/result['stdout']['file']),result['stdout']['sha256'])
    def test_output_is_written_before_exit(self):
        item=self.item('import time;print("FIRST",flush=True);time.sleep(1);print("LAST",flush=True)')
        result={}
        thread=threading.Thread(target=lambda:result.update(runner.run_test(item,self.evidence)))
        thread.start()
        try:
            deadline=time.monotonic()+3
            seen=False
            while time.monotonic()<deadline:
                files=list(self.evidence.glob('*.stdout.txt')) if self.evidence.exists() else []
                if files and b'FIRST' in files[0].read_bytes():
                    seen=thread.is_alive();break
                time.sleep(.02)
            self.assertTrue(seen,'Saída deve existir enquanto o teste ainda está ativo')
        finally:thread.join(5)
        self.assertEqual('Passed',result['status'])
    def test_failure_has_exit_code_and_explicit_retry_only(self):
        item=self.item('import sys;print("FAIL");sys.exit(23)')
        result=runner.run_test(item,self.evidence)
        self.assertEqual(('Failed',23),(result['status'],result['exit_code']))
        with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
        repeated=runner.run_test(item,self.evidence,retry_failed=True)
        self.assertNotEqual(result['operation'],repeated['operation'])
    def test_timeout_is_not_success(self):
        item=self.item('import time;print("BEGIN",flush=True);time.sleep(30)',.2)
        result=runner.run_test(item,self.evidence)
        self.assertEqual('TimedOut',result['status'])
        self.assertLess(result['elapsed_seconds'],8)
        self.assertIn('BEGIN',(self.evidence/result['stdout']['file']).read_text())
    def test_passed_resume_does_not_start_process_again(self):
        item=self.item();first=runner.run_test(item,self.evidence)
        second=runner.run_test(item,self.evidence)
        self.assertTrue(second['skipped']);self.assertEqual(first['operation'],second['operation'])
        self.assertEqual(2,len((self.evidence/'events.jsonl').read_text().splitlines()))
    def test_changed_binary_or_input_is_rejected_before_launch(self):
        item=self.item();item['sha256']='0'*64
        with self.assertRaises(ValueError):runner.run_test(item,self.evidence)
        item=self.item();self.fixture.write_text('print("changed")')
        with self.assertRaises(ValueError):runner.run_test(item,self.evidence)
        self.assertFalse((self.evidence/'state.json').exists())
    def test_tampered_success_evidence_is_not_silently_skipped(self):
        item=self.item();result=runner.run_test(item,self.evidence)
        (self.evidence/result['stdout']['file']).write_text('alterado')
        with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
    def test_interrupted_operation_blocks_other_test(self):
        item=self.item();self.evidence.mkdir()
        runner.atomic_json(self.evidence/'state.json',dict(schema=1,tests={'other':dict(status='Running',pid=123)}))
        with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
    def test_concurrent_invocation_is_refused(self):
        item=self.item();self.evidence.mkdir()
        with runner.EvidenceLock(self.evidence):
            with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
    def test_other_process_holding_lock_blocks_new_group(self):
        item=self.item();self.evidence.mkdir();holder=self.root/'holder.py'
        holder.write_text('import importlib.util,sys\nfrom pathlib import Path\ns=importlib.util.spec_from_file_location("r",'+repr(str(ROOT/'scripts/test_evidence_runner.py'))+');r=importlib.util.module_from_spec(s);s.loader.exec_module(r)\nwith r.EvidenceLock(Path('+repr(str(self.evidence))+')):\n print("LOCKED",flush=True)\n sys.stdin.readline()\n',encoding='utf-8')
        child=subprocess.Popen([sys.executable,str(holder)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True)
        try:
            self.assertEqual('LOCKED',child.stdout.readline().strip())
            with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
        finally:
            child.communicate('\n',timeout=5)
        self.assertEqual(0,child.returncode)
    def test_invalid_state_is_preserved(self):
        item=self.item();self.evidence.mkdir();path=self.evidence/'state.json';path.write_text('{broken')
        with self.assertRaises(ValueError):runner.run_test(item,self.evidence)
        self.assertEqual('{broken',path.read_text())
    def test_launch_failure_recorded_without_test_success(self):
        fake=self.root/'TestInvalid.exe';fake.write_bytes(b'not an executable')
        item=dict(id='bad',executable=str(fake),sha256=runner.digest(fake),arguments=[],timeout_seconds=1)
        result=runner.run_test(item,self.evidence)
        self.assertEqual('LaunchFailed',result['status']);self.assertIsNone(result['exit_code'])
    def test_output_flood_is_drained_with_storage_cap(self):
        result=runner.run_test(self.item('import sys;sys.stdout.write("x"*2097152)'),self.evidence)
        self.assertEqual('Passed',result['status']);self.assertTrue(result['stdout']['truncated'])
        self.assertEqual(runner.OUTPUT_LIMIT,(self.evidence/result['stdout']['file']).stat().st_size)
        self.assertEqual(2097152,result['stdout']['total_bytes'])
    def test_cli_security_gate_blocks_before_executable_lookup(self):
        manifest=self.root/'manifest.json';manifest.write_text(json.dumps(dict(schema=1,security_clearance='pending',tests=[])))
        result=subprocess.run([sys.executable,str(ROOT/'scripts/test_evidence_runner.py'),'--manifest',str(manifest),'--evidence',str(self.evidence),'--test','x'],capture_output=True)
        self.assertNotEqual(0,result.returncode);self.assertFalse(self.evidence.exists())
    def test_status_does_not_require_or_restore_executables(self):
        self.evidence.mkdir();data=dict(schema=1,tests={'missing':dict(status='Passed',artifact_sha256='0'*64)})
        runner.atomic_json(self.evidence/'state.json',data)
        result=subprocess.run([sys.executable,str(ROOT/'scripts/test_evidence_runner.py'),'--status','--evidence',str(self.evidence)],capture_output=True,text=True,encoding='utf-8')
        self.assertEqual(0,result.returncode);self.assertEqual(data,json.loads(result.stdout))
        self.assertFalse((self.evidence/'events.jsonl').exists())
    def test_transport_reset_after_dispatch_has_unknown_outcome(self):
        result=dict(success=False,data=dict(exit_code=255,stderr='client_loop: send disconnect: Connection reset'),error=dict(code='remote_command_failed',outcome='failed'))
        self.assertEqual('RemoteOutcomeUnknown',runner.classify_transport(result))
    def test_connection_timeout_before_dispatch_is_not_started(self):
        result=dict(success=False,data=dict(exit_code=255,stderr='ssh: connect to host 1.2.3.4 port 22: Connection timed out'))
        self.assertEqual('NotStarted',runner.classify_transport(result))
    def test_authentication_failure_is_not_test_failure(self):
        result=dict(success=False,error=dict(message='Permission denied (publickey).'))
        self.assertEqual('NotStarted',runner.classify_transport(result))
    def test_successful_transport_is_not_automatically_passed_test(self):
        self.assertEqual('CommandCompleted',runner.classify_transport(dict(success=True,data=dict(exit_code=0))))
    def test_remote_command_error_preserves_command_failure(self):
        self.assertEqual('CommandFailed',runner.classify_transport(dict(success=False,data=dict(exit_code=1))))
    def test_unknown_transport_is_not_automatically_retried(self):
        self.assertEqual('RemoteOutcomeUnknown',runner.classify_transport(dict(success=False,error=dict(code='outcome_unknown'))))
    def test_abrupt_runner_exit_keeps_partial_output_and_blocks_resume(self):
        finished=self.root/'child_finished.txt'
        item=self.item('from pathlib import Path;import time;print("FIRST",flush=True);time.sleep(.5);Path('+repr(str(finished))+').write_text("done")')
        bridge=self.root/'bridge.py'
        bridge.write_text('''import importlib.util,json,os,threading,time
from pathlib import Path
spec=importlib.util.spec_from_file_location('r', '''+repr(str(ROOT/'scripts/test_evidence_runner.py'))+''')
r=importlib.util.module_from_spec(spec);spec.loader.exec_module(r)
root=Path('''+repr(str(self.evidence))+''')
def crash_after_evidence():
 for i in range(200):
  files=list(root.glob('*.stdout.txt')) if root.exists() else []
  if files and b'FIRST' in files[0].read_bytes():os._exit(73)
  time.sleep(.01)
threading.Thread(target=crash_after_evidence,daemon=True).start()
r.run_test(json.loads('''+repr(json.dumps(item))+'''),root)
''',encoding='utf-8')
        process=subprocess.run([sys.executable,str(bridge)],capture_output=True,timeout=8)
        self.assertEqual(73,process.returncode)
        deadline=time.monotonic()+3
        while not finished.exists() and time.monotonic()<deadline:time.sleep(.02)
        self.assertTrue(finished.exists(),'Somente o subprocesso próprio da simulação deve terminar')
        self.assertEqual('Running',runner.load_state(self.evidence)['tests']['fixture']['status'])
        self.assertIn(b'FIRST',next(self.evidence.glob('*.stdout.txt')).read_bytes())
        with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
        state=runner.load_state(self.evidence)['tests']['fixture']
        reviewed=runner.review_interrupted(self.evidence,'fixture',state['operation'],'Fixture própria terminou; saída parcial preservada.',True)
        self.assertEqual('InterruptedReviewed',reviewed['status']);self.assertEqual('NotPassed',reviewed['review']['result'])
        with self.assertRaises(RuntimeError):runner.run_test(item,self.evidence)
        repeated=runner.run_test(item,self.evidence,retry_failed=True)
        self.assertEqual('Passed',repeated['status']);self.assertNotEqual(state['operation'],repeated['operation'])
    def test_manual_review_does_not_release_running_pid(self):
        self.evidence.mkdir();item=dict(status='Running',pid=os.getpid(),operation='op')
        runner.atomic_json(self.evidence/'state.json',dict(schema=1,tests={'x':item}))
        with self.assertRaises(RuntimeError):runner.review_interrupted(self.evidence,'x','op','não encerrar processo',True)
        self.assertEqual('Running',runner.load_state(self.evidence)['tests']['x']['status'])
    def test_manual_review_requires_confirmation_and_same_operation(self):
        self.evidence.mkdir();runner.atomic_json(self.evidence/'state.json',dict(schema=1,tests={'x':dict(status='Running',pid=os.getpid(),operation='op')}))
        with self.assertRaises(ValueError):runner.review_interrupted(self.evidence,'x','op','motivo',False)
        with self.assertRaises(RuntimeError):runner.review_interrupted(self.evidence,'x','other','motivo',True)

if __name__=='__main__':unittest.main(verbosity=2)
