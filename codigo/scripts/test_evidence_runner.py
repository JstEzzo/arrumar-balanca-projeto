"""One explicit local test per call; durable evidence, no SSH or device operations.

This runner is not authorization to execute quarantined/missing files. Never use
it to restore, resend, rename or bypass endpoint protection.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import threading
import time
import uuid
import getpass
from datetime import datetime, timezone

SCHEMA = 1
OUTPUT_LIMIT = 1024 * 1024

def classify_transport(envelope):
    """A successful SSH command is not a passed test. No automatic retries."""
    data = envelope.get('data') or {}
    error = envelope.get('error') or {}
    text = str(data.get('stderr', '')) + ' ' + str(error.get('message', ''))
    if error.get('code') == 'outcome_unknown' or error.get('outcome') == 'unknown':
        return 'RemoteOutcomeUnknown'
    if any(word in text.lower() for word in ('connection reset', 'broken pipe', 'connection closed', 'client_loop:')):
        return 'RemoteOutcomeUnknown'
    if not envelope.get('success') and any(word in text.lower() for word in ('connect to host', 'could not resolve hostname', 'permission denied (publickey')):
        return 'NotStarted'
    if envelope.get('success'):
        return 'CommandCompleted'
    if data.get('exit_code') not in (None, 255):
        return 'CommandFailed'
    return 'RemoteOutcomeUnknown'

def utc():
    return datetime.now(timezone.utc).isoformat()

def digest(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(65536), b''):
            h.update(chunk)
    return h.hexdigest().upper()

def atomic_json(path, data):
    path = Path(path)
    temp = path.with_name(path.name + '.' + uuid.uuid4().hex + '.tmp')
    try:
        with open(temp, 'x', encoding='utf-8', newline='\n') as f:
            json.dump(data, f, ensure_ascii=False, indent=2)
            f.flush()
            os.fsync(f.fileno())
        os.replace(temp, path)
    finally:
        if temp.exists():
            temp.unlink()

class EvidenceLock:
    def __init__(self, root):
        self.path = Path(root) / 'execution.lock'
        self.stream = None

    def __enter__(self):
        self.stream = open(self.path, 'a+b')
        self.stream.seek(0, 2)
        if not self.stream.tell():
            self.stream.write(b'0')
            self.stream.flush()
        self.stream.seek(0)
        try:
            if os.name == 'nt':
                import msvcrt
                msvcrt.locking(self.stream.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(self.stream, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except (OSError, IOError):
            self.stream.close()
            self.stream = None
            raise RuntimeError('Outra execução mantém a pasta de evidências bloqueada.')
        return self

    def __exit__(self, *args):
        if self.stream:
            self.stream.seek(0)
            if os.name == 'nt':
                import msvcrt
                msvcrt.locking(self.stream.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                import fcntl
                fcntl.flock(self.stream, fcntl.LOCK_UN)
            self.stream.close()

def event(root, kind, **data):
    # Start/finalization errors propagate; a test must not start without evidence.
    record = dict(schema=SCHEMA, utc=utc(), kind=kind, **data)
    with open(Path(root) / 'events.jsonl', 'a', encoding='utf-8', newline='\n') as f:
        f.write(json.dumps(record, ensure_ascii=False) + '\n')
        f.flush()
        os.fsync(f.fileno())

def load_state(root):
    path = Path(root) / 'state.json'
    if not path.exists():
        return dict(schema=SCHEMA, tests={})
    if path.stat().st_size > 2 * 1024 * 1024:
        raise ValueError('Estado excessivo; revisão necessária.')
    data = json.loads(path.read_text(encoding='utf-8'))
    if data.get('schema') != SCHEMA or not isinstance(data.get('tests'), dict):
        raise ValueError('Estado inválido; não será descartado.')
    return data

def validate_test(spec):
    name = spec.get('id', '')
    if not name or len(name) > 80 or not all(c.isalnum() or c in '_-' for c in name):
        raise ValueError('Identificador de teste inválido.')
    exe = Path(spec['executable'])
    if not exe.is_absolute() or exe.is_symlink() or not exe.is_file():
        raise ValueError('Executável ausente ou redirecionado; não reenviar automaticamente.')
    if digest(exe) != spec.get('sha256', '').upper():
        raise ValueError('Hash do executável divergente.')
    timeout = spec.get('timeout_seconds', 0)
    if isinstance(timeout, bool) or not isinstance(timeout, (int, float)) or not 0.1 <= timeout <= 600:
        raise ValueError('Timeout fora de 0,1 a 600 segundos.')
    args = spec.get('arguments', [])
    if not isinstance(args, list) or len(args) > 32 or any(not isinstance(a, str) or len(a) > 4096 or '\0' in a for a in args):
        raise ValueError('Argumentos inválidos; comandos de shell não são aceitos.')
    for item in spec.get('inputs', []):
        path = Path(item['path'])
        if not path.is_absolute() or path.is_symlink() or not path.is_file() or digest(path) != item['sha256'].upper():
            raise ValueError('Entrada do teste ausente ou com hash divergente.')
    return exe, args, float(timeout)

def fingerprint(spec):
    return hashlib.sha256(json.dumps(spec, sort_keys=True, ensure_ascii=False).encode('utf-8')).hexdigest()

def _capture(pipe, path, stats, failures):
    try:
        total = stored = 0
        with open(path, 'xb', buffering=0) as target:
            while True:
                chunk = pipe.read(4096)
                if not chunk:
                    break
                total += len(chunk)
                part = chunk[:max(0, OUTPUT_LIMIT - stored)]
                if part:
                    target.write(part)
                    stored += len(part)
                    # Output is persisted while the process is alive, not only at exit.
                    os.fsync(target.fileno())
            stats.update(total_bytes=total, stored_bytes=stored, truncated=total > stored)
    except Exception as ex:
        failures.append(type(ex).__name__ + ': ' + str(ex))
    finally:
        pipe.close()

def verify_passed(root, previous, expected):
    if previous.get('fingerprint') != expected:
        raise RuntimeError('Manifesto mudou; usar nova pasta de evidências para outro artefato.')
    for key in ('stdout', 'stderr'):
        item = previous.get(key, {})
        path = Path(root) / item.get('file', '')
        if not path.is_file() or digest(path) != item.get('sha256'):
            raise RuntimeError('Evidência de aprovação ausente/adulterada; não repetir silenciosamente.')

def process_running(pid):
    if not isinstance(pid, int) or pid <= 0:
        raise RuntimeError('PID anterior não confirmado; revisão de suporte necessária.')
    if os.name == 'nt':
        import ctypes
        from ctypes import wintypes
        kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        kernel.OpenProcess.restype = wintypes.HANDLE
        kernel.GetExitCodeProcess.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)]
        kernel.CloseHandle.argtypes = [wintypes.HANDLE]
        handle = kernel.OpenProcess(0x1000, False, pid)
        if not handle:
            error = ctypes.get_last_error()
            if error == 87:
                return False
            raise RuntimeError('Não foi possível consultar o processo anterior; erro ' + str(error))
        try:
            code = wintypes.DWORD()
            if not kernel.GetExitCodeProcess(handle, ctypes.byref(code)):
                raise RuntimeError('Estado do processo anterior indisponível.')
            return code.value == 259
        finally:
            kernel.CloseHandle(handle)
    try:
        os.kill(pid, 0)  # Signal 0 checks existence; no process is stopped.
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        raise RuntimeError('Processo anterior não consultável; revisão necessária.')

def review_interrupted(root, name, operation, reason, confirmed_not_running=False):
    root = Path(root).resolve()
    if not confirmed_not_running or not reason or len(reason) > 1000:
        raise ValueError('Revisão exige confirmação explícita e motivo de até 1000 caracteres.')
    with EvidenceLock(root):
        state = load_state(root)
        item = state['tests'].get(name)
        if not item or item.get('operation') != operation or item.get('status') not in ('Running', 'OutcomeUnknown'):
            raise RuntimeError('A operação pendente não é a indicada; nenhuma alteração feita.')
        if process_running(item.get('pid')):
            raise RuntimeError('PID anterior ainda está ativo (ou foi reutilizado); revisão bloqueada, nenhum processo encerrado.')
        event(root, 'ReviewedInterrupted', test=name, operation=operation, reason=reason, reviewer=getpass.getuser())
        item['status'] = 'InterruptedReviewed'
        item['review'] = dict(utc=utc(), reason=reason, reviewer=getpass.getuser(), result='NotPassed')
        atomic_json(root/'state.json', state)
        return dict(item)

def run_test(spec, root, retry_failed=False):
    root = Path(root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    exe, args, timeout = validate_test(spec)
    expected = fingerprint(spec)
    with EvidenceLock(root):
        state = load_state(root)
        # Unknown/running operations block the whole suite, not merely the same ID.
        if any(t.get('status') in ('Running', 'OutcomeUnknown') for t in state['tests'].values()):
            raise RuntimeError('Há teste interrompido/indeterminado; conferir processo e revisar evidências antes de retomar.')
        previous = state['tests'].get(spec['id'])
        if previous and previous.get('status') == 'Passed':
            verify_passed(root, previous, expected)
            return dict(previous, skipped=True)
        if previous and not retry_failed:
            raise RuntimeError('Tentativa anterior não aprovada; repetição exige pedido explícito.')
        if previous and previous.get('fingerprint') != expected:
            raise RuntimeError('Artefato mudou; usar outra pasta de evidências.')
        operation = uuid.uuid4().hex
        run = dict(id=spec['id'], operation=operation, fingerprint=expected,
                   artifact_sha256=digest(exe), version=spec.get('version', 'não informada'),
                   status='Running', started_utc=utc(), exit_code=None,
                   timeout_seconds=timeout, transport='local', machine=os.environ.get('COMPUTERNAME', os.uname().nodename if hasattr(os, 'uname') else 'unknown'))
        for key in ('stdout', 'stderr'):
            run[key] = dict(file=operation + '.' + key + '.txt')
        state['tests'][spec['id']] = run
        atomic_json(root / 'state.json', state)
        event(root, 'Started', test=spec['id'], operation=operation, sha256=run['artifact_sha256'])
        process = None
        watch = time.monotonic()
        workers = []
        failures = []
        timed_out = False
        try:
            process = subprocess.Popen([str(exe)] + args, cwd=str(root), stdin=subprocess.DEVNULL,
                                       stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                       shell=False, bufsize=0)
            run['pid'] = process.pid
            atomic_json(root / 'state.json', state)
            for key, pipe in [('stdout', process.stdout), ('stderr', process.stderr)]:
                thread = threading.Thread(target=_capture, args=(pipe, root / run[key]['file'], run[key], failures), daemon=True)
                thread.start()
                workers.append(thread)
            try:
                run['exit_code'] = process.wait(timeout=timeout)
            except subprocess.TimeoutExpired:
                timed_out = True
                # Only the test process created by this call. Never attach/kill by name/PID.
                process.kill()
                run['exit_code'] = process.wait(timeout=5)
            for thread in workers:
                thread.join(5)
            if any(t.is_alive() for t in workers):
                run['status'] = 'OutcomeUnknown'
                run['error'] = 'Captura ainda ativa; pode haver descendente do teste mantendo o canal aberto.'
            elif failures:
                run['status'] = 'EvidenceFailed'
                run['error'] = '; '.join(failures)
            else:
                run['status'] = 'TimedOut' if timed_out else 'Passed' if run['exit_code'] == 0 else 'Failed'
                for key in ('stdout', 'stderr'):
                    run[key]['sha256'] = digest(root / run[key]['file'])
        except Exception as ex:
            run['status'] = 'OutcomeUnknown' if process is not None and process.poll() is None else 'LaunchFailed'
            run['error'] = type(ex).__name__ + ': ' + str(ex)
        finally:
            run['elapsed_seconds'] = time.monotonic() - watch
            run['finished_utc'] = utc()
            atomic_json(root / 'state.json', state)
            event(root, 'Finished', test=spec['id'], operation=operation, status=run['status'], exit_code=run['exit_code'])
        return dict(run)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest', type=Path)
    parser.add_argument('--evidence', type=Path, required=True)
    parser.add_argument('--test', help='Exactly one explicit test ID')
    parser.add_argument('--status', action='store_true', help='Read evidence only; no executable or manifest required')
    parser.add_argument('--retry-failed', action='store_true')
    parser.add_argument('--review-interrupted', action='store_true')
    parser.add_argument('--operation')
    parser.add_argument('--reason')
    parser.add_argument('--confirmed-not-running', action='store_true')
    args = parser.parse_args()
    if args.status:
        if args.review_interrupted or args.retry_failed:
            raise ValueError('Consulta de estado não pode ser combinada com alteração/repetição.')
        print(json.dumps(load_state(args.evidence), ensure_ascii=False))
        return 0
    if not args.test:
        raise ValueError('Selecione exatamente um teste.')
    if args.review_interrupted:
        print(json.dumps(review_interrupted(args.evidence, args.test, args.operation, args.reason, args.confirmed_not_running), ensure_ascii=False))
        return 0
    if args.manifest is None:
        raise ValueError('Manifesto necessário para execução.')
    manifest = json.loads(args.manifest.read_text(encoding='utf-8-sig'))
    if manifest.get('schema') != SCHEMA or manifest.get('security_clearance') != 'approved_by_responsible_team':
        raise RuntimeError('Execução não liberada pela equipe responsável; não contornar bloqueios de proteção.')
    tests = manifest.get('tests', [])
    names = [t.get('id') for t in tests]
    if len(names) != len(set(names)):
        raise ValueError('IDs duplicados no manifesto.')
    choices = [t for t in tests if t.get('id') == args.test]
    if len(choices) != 1:
        raise ValueError('Teste não localizado ou ambíguo.')
    selected = Path(choices[0]['executable'])
    if not selected.name.startswith('Test') or selected.suffix.lower() != '.exe':
        raise ValueError('CLI limitada aos executáveis Test*.exe; não executa o aplicativo ou a homologação física.')
    result = run_test(choices[0], args.evidence, args.retry_failed)
    print(json.dumps(result, ensure_ascii=False))
    return 0 if result['status'] == 'Passed' else 1

if __name__ == '__main__':
    raise SystemExit(main())
