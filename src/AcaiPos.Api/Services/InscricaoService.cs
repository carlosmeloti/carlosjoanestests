using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Repositories;
using AcaiPos.Api.Seguranca;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class InscricaoService : IInscricaoService
{
    private readonly ILojaRepository _lojas;
    private readonly ITerminalRepository _terminais;
    private readonly IUnitOfWork _unitOfWork;
    private readonly CentralDbContext _db;
    private readonly ILogger<InscricaoService> _logger;

    public InscricaoService(
        ILojaRepository lojas,
        ITerminalRepository terminais,
        IUnitOfWork unitOfWork,
        CentralDbContext db,
        ILogger<InscricaoService> logger)
    {
        _lojas = lojas;
        _terminais = terminais;
        _unitOfWork = unitOfWork;
        _db = db;
        _logger = logger;
    }

    public async Task<InscricaoResponse> InscreverAsync(InscricaoRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CodigoLoja)
            || string.IsNullOrWhiteSpace(request.NomeLoja)
            || string.IsNullOrWhiteSpace(request.CodigoTerminal)
            || string.IsNullOrWhiteSpace(request.NomeTerminal))
            throw new RecusaApiException("Loja e terminal são obrigatórios.");

        Store store;
        try
        {
            store = await ObterOuCriarLojaAsync(request, cancellationToken);
        }
        catch (DomainException ex)
        {
            throw new RecusaApiException(ex.Message);
        }

        var codigoTerminal = request.CodigoTerminal.Trim().ToUpperInvariant();
        var terminal = await _terminais.ObterPorLojaECodigoAsync(store.Id, codigoTerminal, cancellationToken);

        if (terminal is null)
        {
            try
            {
                terminal = Terminal.Create(store.Id, request.CodigoTerminal, request.NomeTerminal);
            }
            catch (DomainException ex)
            {
                throw new RecusaApiException(ex.Message);
            }

            _terminais.Adicionar(terminal);
        }

        var hashAtual = _terminais.LerSegredoHash(terminal);
        if (!string.IsNullOrEmpty(hashAtual))
            throw new RecusaApiException("Segredo do terminal já foi emitido.", StatusCodes.Status409Conflict);

        var segredo = SegredoHasher.Gerar();
        _terminais.GravarSegredo(terminal, SegredoHasher.Hash(segredo), DateTime.UtcNow);
        await _unitOfWork.SalvarAsync(cancellationToken);

        _logger.LogInformation("Terminal {TerminalId} da loja {StoreId} inscrito.", terminal.Id, store.Id);
        return new InscricaoResponse(store.Id, terminal.Id, segredo);
    }

    private async Task<Store> ObterOuCriarLojaAsync(InscricaoRequest request, CancellationToken cancellationToken)
    {
        var codigo = request.CodigoLoja.Trim().ToUpperInvariant();
        var store = await _lojas.ObterPorCodigoAsync(codigo, cancellationToken);
        var empresa = await EmpresaUnicaAsync(request.NomeLoja, cancellationToken);
        if (store is not null)
        {
            if (_db.Entry(store).Property<Guid>("EmpresaId").CurrentValue == Guid.Empty)
                _db.Entry(store).Property("EmpresaId").CurrentValue = empresa.Id;
            return store;
        }

        store = Store.Create(request.CodigoLoja, request.NomeLoja);
        _lojas.Adicionar(store);
        _db.Entry(store).Property("EmpresaId").CurrentValue = empresa.Id;
        await CopiarUsuariosAsync(store.Id, cancellationToken);
        await CatalogoPosicao.CopiarParaLojaNovaAsync(_db, store.Id, cancellationToken);
        return store;
    }

    private async Task<Empresa> EmpresaUnicaAsync(string nomeLoja, CancellationToken cancellationToken)
    {
        var empresa = await _db.Empresas.FirstOrDefaultAsync(cancellationToken);
        if (empresa is not null)
            return empresa;

        empresa = Empresa.Criar(string.IsNullOrWhiteSpace(nomeLoja) ? "Empresa" : nomeLoja);
        _db.Empresas.Add(empresa);
        return empresa;
    }

    private async Task CopiarUsuariosAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        var vinculos = await _db.VinculosLoja.ToListAsync(cancellationToken);
        foreach (var grupo in vinculos.GroupBy(item => item.UsuarioId))
        {
            if (grupo.Any(item => item.LojaId == lojaId))
                continue;

            _db.VinculosLoja.Add(VinculoLoja.Criar(grupo.Key, lojaId, grupo.First().Papel));
        }
    }
}
