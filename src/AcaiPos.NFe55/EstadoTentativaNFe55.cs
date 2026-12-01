namespace AcaiPos.NFe55;

public enum EstadoTentativaNFe55
{
    NaoTransmitida = 0,
    EmProcessamento = 1,
    AguardandoConfirmacao = 2,
    Autorizada = 3,
    Rejeitada = 4,
    Desconhecida = 5,
    Denegada = 6
}
