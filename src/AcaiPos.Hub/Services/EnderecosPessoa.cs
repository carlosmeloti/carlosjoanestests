using AcaiPos.Application.Sync;
using AcaiPos.Domain.Entities;
using AcaiPos.Hub.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Services;

internal static class EnderecosPessoa
{
    public static async Task SubstituirAsync(
        HubDbContext db,
        Guid pessoaId,
        List<EnderecoRemoto>? enderecos,
        CancellationToken cancellationToken)
    {
        if (enderecos is null)
            return;

        var atuais = await db.PessoaEnderecos.Where(item => item.PessoaId == pessoaId).ToListAsync(cancellationToken);
        var criados = enderecos.Select(item => ClienteEndereco.Criar(
            pessoaId,
            item.Id == Guid.Empty ? null : item.Id,
            item.Apelido,
            item.Logradouro,
            item.Numero,
            item.Complemento,
            item.Bairro,
            item.Cidade,
            item.Uf,
            item.Cep,
            item.Entrega,
            item.Ibge)).ToList();
        ClienteEndereco.UmaEntrega(criados);
        var mantidos = criados.Select(item => item.Id).ToHashSet();
        db.PessoaEnderecos.RemoveRange(atuais.Where(item => !mantidos.Contains(item.Id)));
        foreach (var criado in criados)
        {
            var atual = atuais.FirstOrDefault(item => item.Id == criado.Id);
            if (atual is null)
            {
                db.PessoaEnderecos.Add(new EspelhoPessoaEndereco { Id = criado.Id, PessoaId = pessoaId });
                atual = db.PessoaEnderecos.Local.First(item => item.Id == criado.Id);
            }

            atual.Apelido = criado.Apelido;
            atual.Logradouro = criado.Logradouro;
            atual.Numero = criado.Numero;
            atual.Complemento = criado.Complemento;
            atual.Bairro = criado.Bairro;
            atual.Cidade = criado.Cidade;
            atual.Uf = criado.Uf;
            atual.Cep = criado.Cep;
            atual.Ibge = criado.Ibge;
            atual.Entrega = criado.Entrega;
        }
    }

    public static EnderecoRemoto Mapear(EspelhoPessoaEndereco item) => new()
    {
        Id = item.Id,
        Apelido = item.Apelido,
        Logradouro = item.Logradouro,
        Numero = item.Numero,
        Complemento = item.Complemento,
        Bairro = item.Bairro,
        Cidade = item.Cidade,
        Uf = item.Uf,
        Cep = item.Cep,
        Ibge = item.Ibge,
        Entrega = item.Entrega
    };
}
