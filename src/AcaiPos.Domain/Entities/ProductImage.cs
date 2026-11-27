using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

/// <summary>
/// Foto de um produto. O conteúdo já entra reduzido, em base64, para caber no SQLite, no MySQL e no ciclo.
/// </summary>
public sealed class ProductImage : AuditableEntity
{
    public const int Maximo = 5;
    public const int TetoBase64 = 200_000;
    public const int LadoMaximo = 800;

    public Guid ProductId { get; private set; }
    public int Ordem { get; private set; }
    public string Conteudo { get; private set; } = string.Empty;
    public bool EhVitrine { get; private set; }

    private ProductImage()
    {
    }

    public static ProductImage Criar(Guid productId, int ordem, string conteudo, bool ehVitrine)
    {
        Validar(ordem, conteudo);
        return new ProductImage
        {
            ProductId = productId,
            Ordem = ordem,
            Conteudo = conteudo,
            EhVitrine = ehVitrine
        };
    }

    public static ProductImage Receber(
        Guid id,
        Guid productId,
        int ordem,
        string conteudo,
        bool ehVitrine,
        DateTime updatedAt)
    {
        var imagem = Criar(productId, ordem, conteudo, ehVitrine);
        imagem.AdotarId(id);
        imagem.Regravar(ordem, conteudo, ehVitrine, updatedAt);
        return imagem;
    }

    public void Regravar(int ordem, string conteudo, bool ehVitrine, DateTime updatedAt)
    {
        Validar(ordem, conteudo);
        Ordem = ordem;
        Conteudo = conteudo;
        EhVitrine = ehVitrine;
        DeletedAt = null;
        UpdatedAt = updatedAt;
        SyncStatus = SyncStatus.Synced;
    }

    public void AlinharPendente(DateTime quando)
    {
        CreatedAt = quando;
        UpdatedAt = quando;
        DeletedAt = null;
        SyncStatus = SyncStatus.Pending;
    }

    public void Encerrar(DateTime quando, bool sincronizada)
    {
        DeletedAt = quando;
        UpdatedAt = quando;
        SyncStatus = sincronizada ? SyncStatus.Synced : SyncStatus.Pending;
    }

    private static void Validar(int ordem, string conteudo)
    {
        if (ordem < 1 || ordem > Maximo)
            throw new DomainException("A ordem da imagem fica entre 1 e 5.");

        if (string.IsNullOrWhiteSpace(conteudo) || conteudo.Length > TetoBase64)
            throw new DomainException("A imagem passa do tamanho permitido.");
    }
}
