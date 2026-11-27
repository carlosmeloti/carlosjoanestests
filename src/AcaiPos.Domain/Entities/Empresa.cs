using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public sealed class Empresa : Entity
{
    public string Nome { get; private set; } = string.Empty;
    public string? Cnpj { get; private set; }
    public string? RazaoSocial { get; private set; }
    public string? NomeFantasia { get; private set; }
    public string? Cnae { get; private set; }
    public string? RegimeTributario { get; private set; }
    public string? Cep { get; private set; }
    public string? Logradouro { get; private set; }
    public string? Numero { get; private set; }
    public string? Complemento { get; private set; }
    public string? NomeBairro { get; private set; }
    public string? Localidade { get; private set; }
    public string? Uf { get; private set; }
    public string? Ibge { get; private set; }
    public int Crt { get; private set; } = 1;
    public decimal AliquotaPis { get; private set; }
    public decimal AliquotaCofins { get; private set; }

    private Empresa()
    {
    }

    public static Empresa Criar(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome da empresa é obrigatório.");

        return new Empresa { Nome = nome.Trim() };
    }

    public void DefinirFiscal(int crt, decimal aliquotaPis, decimal aliquotaCofins)
    {
        if (crt is < 1 or > 4)
            throw new DomainException("CRT deve ser 1, 2, 3 ou 4.");
        if (aliquotaPis < 0 || aliquotaCofins < 0)
            throw new DomainException("Alíquota de PIS e COFINS não pode ser negativa.");

        Crt = crt;
        AliquotaPis = decimal.Round(aliquotaPis, 4);
        AliquotaCofins = decimal.Round(aliquotaCofins, 4);
    }
}
