namespace AcaiPos.Domain.Entities;

public sealed class CodigoCrt
{
    public int Codigo { get; private set; }
    public string Descricao { get; private set; } = string.Empty;

    private CodigoCrt()
    {
    }
}
