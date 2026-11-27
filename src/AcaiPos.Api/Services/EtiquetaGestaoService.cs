using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Etiquetas;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class EtiquetaGestaoService
{
    private readonly CentralDbContext _db;

    public EtiquetaGestaoService(CentralDbContext db) => _db = db;

    public async Task<ListaEtiquetasGestao> ListarAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var loja = await LojaAsync(lojaId, cancellationToken);
        var modelos = await _db.ModelosEtiqueta
            .Include(item => item.Elementos)
            .Where(item => item.LojaId == lojaId)
            .OrderByDescending(item => item.Padrao)
            .ThenBy(item => item.Nome)
            .ToListAsync(cancellationToken);
        return new ListaEtiquetasGestao
        {
            NomeLoja = loja.Name,
            Itens = modelos.Select(Mapear).ToList()
        };
    }

    public async Task<ModeloEtiquetaGestao> CriarAsync(Guid lojaId, ModeloEtiquetaGestao pedido, CancellationToken cancellationToken)
    {
        await LojaAsync(lojaId, cancellationToken);
        var modelo = ModeloEtiqueta.Criar(
            lojaId,
            pedido.Nome,
            pedido.LarguraMm,
            pedido.AlturaMm,
            pedido.Colunas,
            pedido.Linhas,
            pedido.EspacoEntreColunasMm,
            pedido.EspacoEntreLinhasMm,
            pedido.Padrao,
            Caixas(pedido),
            pedido.LarguraPapelMm,
            pedido.PosicaoNoPapel);
        if (modelo.Padrao)
            await DesmarcarOutrosAsync(lojaId, modelo.Id, cancellationToken);
        _db.ModelosEtiqueta.Add(modelo);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(modelo);
    }

    public async Task<ModeloEtiquetaGestao> AtualizarAsync(Guid lojaId, Guid id, ModeloEtiquetaGestao pedido, CancellationToken cancellationToken)
    {
        var modelo = await ObterAsync(lojaId, id, cancellationToken);
        var antigos = modelo.Elementos.ToList();
        modelo.Atualizar(
            pedido.Nome,
            pedido.LarguraMm,
            pedido.AlturaMm,
            pedido.Colunas,
            pedido.Linhas,
            pedido.EspacoEntreColunasMm,
            pedido.EspacoEntreLinhasMm,
            pedido.Padrao,
            Caixas(pedido),
            pedido.LarguraPapelMm,
            pedido.PosicaoNoPapel);
        foreach (var antigo in antigos)
        {
            if (!modelo.Elementos.Contains(antigo))
                _db.Remove(antigo);
        }

        if (modelo.Padrao)
            await DesmarcarOutrosAsync(lojaId, modelo.Id, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(modelo);
    }

    public async Task ExcluirAsync(Guid lojaId, Guid id, CancellationToken cancellationToken)
    {
        var modelo = await ObterAsync(lojaId, id, cancellationToken);
        _db.RemoveRange(modelo.Elementos.ToList());
        _db.Remove(modelo);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ModeloEtiqueta> ObterAsync(Guid lojaId, Guid id, CancellationToken cancellationToken)
        => await _db.ModelosEtiqueta
            .Include(item => item.Elementos)
            .FirstOrDefaultAsync(item => item.Id == id && item.LojaId == lojaId, cancellationToken)
            ?? throw new RecusaApiException("Etiqueta não encontrada.", StatusCodes.Status404NotFound);

    private async Task<Store> LojaAsync(Guid lojaId, CancellationToken cancellationToken)
        => await _db.Stores.FirstOrDefaultAsync(item => item.Id == lojaId, cancellationToken)
            ?? throw new RecusaApiException("Loja não encontrada.", StatusCodes.Status404NotFound);

    private async Task DesmarcarOutrosAsync(Guid lojaId, Guid modeloId, CancellationToken cancellationToken)
    {
        var outros = await _db.ModelosEtiqueta
            .Where(item => item.LojaId == lojaId && item.Id != modeloId && item.Padrao)
            .ToListAsync(cancellationToken);
        foreach (var outro in outros)
            outro.DefinirPadrao(false);
    }

    private static List<CaixaModelo> Caixas(ModeloEtiquetaGestao pedido)
        => pedido.Elementos
            .Select(item => new CaixaModelo(item.Propriedade, item.Xmm, item.Ymm, item.LarguraMm, item.AlturaMm, item.Horizontal, item.Vertical))
            .ToList();

    private static ModeloEtiquetaGestao Mapear(ModeloEtiqueta modelo) => new()
    {
        Id = modelo.Id,
        Nome = modelo.Nome,
        LarguraMm = modelo.LarguraMm,
        AlturaMm = modelo.AlturaMm,
        Colunas = modelo.Colunas,
        Linhas = modelo.Linhas,
        EspacoEntreColunasMm = modelo.EspacoEntreColunasMm,
        EspacoEntreLinhasMm = modelo.EspacoEntreLinhasMm,
        LarguraPapelMm = modelo.LarguraPapelMm,
        PosicaoNoPapel = modelo.PosicaoNoPapel,
        Padrao = modelo.Padrao,
        Elementos = modelo.Elementos
            .OrderBy(item => item.Propriedade)
            .Select(item => new ElementoEtiquetaGestao
            {
                Propriedade = item.Propriedade,
                Xmm = item.Xmm,
                Ymm = item.Ymm,
                LarguraMm = item.LarguraMm,
                AlturaMm = item.AlturaMm,
                Horizontal = item.Horizontal,
                Vertical = item.Vertical
            })
            .ToList()
    };
}
