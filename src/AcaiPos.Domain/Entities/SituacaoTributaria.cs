namespace AcaiPos.Domain.Entities;

public sealed class SituacaoTributaria
{
    public string Tipo { get; private set; } = string.Empty;
    public string Codigo { get; private set; } = string.Empty;
    public int Crt { get; private set; }
    public string Descricao { get; private set; } = string.Empty;

    private SituacaoTributaria()
    {
    }
}
