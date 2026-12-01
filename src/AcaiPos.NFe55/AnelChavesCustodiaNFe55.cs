namespace AcaiPos.NFe55;

public sealed class AnelChavesCustodiaNFe55
{
    private readonly Dictionary<byte, byte[]> _chaves;

    public AnelChavesCustodiaNFe55(byte versaoAtual, IReadOnlyDictionary<byte, byte[]> chaves)
    {
        if (versaoAtual == 0 || chaves is not { Count: > 0 } || !chaves.ContainsKey(versaoAtual))
            throw new NFe55Exception("A custódia exige uma versão atual de chave.");
        if (chaves.Keys.Any(versao => versao == 0) || chaves.Values.Any(chave => chave is not { Length: 32 }))
            throw new NFe55Exception("A chave de custódia do certificado é inválida.");

        VersaoAtual = versaoAtual;
        _chaves = chaves.ToDictionary(par => par.Key, par => par.Value.ToArray());
    }

    public byte VersaoAtual { get; }

    public byte[] Obter(byte versao) =>
        _chaves.TryGetValue(versao, out var chave)
            ? chave
            : throw new NFe55Exception("Não foi possível abrir o material do certificado.");

    public static AnelChavesCustodiaNFe55 Unica(byte[] chave) =>
        new(1, new Dictionary<byte, byte[]> { [1] = chave });
}
