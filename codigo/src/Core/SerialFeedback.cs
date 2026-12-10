using System;
using System.ComponentModel;
namespace RepairApp {
    public sealed class SerialOpenException : Win32Exception {
        public SerialOpenException(int code) : base(code,SelectedPort.Text("COM1 não pôde ser aberta | erro ")+code+" — "+new Win32Exception(code).Message) {}
    }
    public sealed class SerialFeedback {
        public string Status,Caption,Weight,Hint,Detail;
        public static bool AccessDenied(Exception error) {
            var opening=error as SerialOpenException;
            return opening!=null&&opening.NativeErrorCode==5;
        }
        public static SerialFeedback Blocked() {
            return new SerialFeedback {
                Status=SelectedPort.Text("COM1 COM ACESSO NEGADO — não foi possível testar a balança."),
                Caption="ESTADO DA BALANÇA NÃO CONFIRMADO",
                Weight="SEM ACESSO",
                Hint=SelectedPort.Text("Outro leitor ou o driver pode bloquear a COM1. Não é possível confirmar se a balança está ligada."),
                Detail=SelectedPort.Text("Erro 5 ocorre antes da recepção. O RDP pode usar a COM1 para o FC; nenhum processo foi encerrado.")
            };
        }
        public static SerialFeedback NoWeight(int bytesReceived) {
            if(bytesReceived<0)throw new ArgumentOutOfRangeException("bytesReceived");
            if(bytesReceived==0)return new SerialFeedback {
                Status="FINALIZADO SEM DADOS — confira se a balança está ligada.",
                Caption="NENHUM DADO RECEBIDO DA BALANÇA",
                Weight="SEM DADOS",
                Hint="A balança pode estar desligada. Confira a alimentação, o cabo e a transmissão.",
                Detail=SelectedPort.Text("A COM1 abriu, mas não recebeu bytes no teste. A causa ainda não foi confirmada.")
            };
            return new SerialFeedback {
                Status="FINALIZADO — chegaram dados, mas nenhum peso legível.",
                Caption="DADOS RECEBIDOS SEM PESO LEGÍVEL",
                Weight="SEM PESO",
                Hint=SelectedPort.Text("Há dados na COM1. Confira 4800/8N1 e o protocolo do equipamento."),
                Detail="Ausência de peso reconhecido não é ausência de dados e não comprova balança desligada."
            };
        }
    }
}
