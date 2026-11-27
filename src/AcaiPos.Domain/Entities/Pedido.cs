using System.Text.RegularExpressions;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class Pedido : Entity
{
    public Guid LojaId { get; private set; }
    public CanalPedido Canal { get; private set; }
    public string? NomePlataforma { get; private set; }
    public string? IdExterno { get; private set; }
    public string Numero { get; private set; } = string.Empty;
    public StatusPedido Status { get; private set; }
    public TipoEntregaPedido TipoEntrega { get; private set; }
    public Guid? ClienteId { get; private set; }
    public string? ClienteNome { get; private set; }
    public Guid? VendedorId { get; private set; }
    public string? VendedorNome { get; private set; }
    public string? Telefone { get; private set; }
    public string? Endereco { get; private set; }
    public string? Observacao { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Desconto { get; private set; }
    public decimal Acrescimo { get; private set; }
    public decimal Total { get; private set; }
    public Guid? FormaPagamentoId { get; private set; }
    public string? FormaPagamentoDescricao { get; private set; }
    public SituacaoPagamentoPedido Pagamento { get; private set; }
    public Guid? SaleId { get; private set; }
    public string? Ticket { get; private set; }
    public Guid? CashRegisterId { get; private set; }
    public bool EnvioPendente { get; private set; }
    public bool PendenteHub { get; private set; }
    public string? ErroHub { get; private set; }
    public string? MotivoCancelamento { get; private set; }
    public bool LevaMaquineta { get; private set; }
    public MomentoPix MomentoPix { get; private set; }
    public EstadoCobrancaPix CobrancaPix { get; private set; }
    public string? ReferenciaPix { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime? FinalizadoEm { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<PedidoItem> _itens = [];
    public IReadOnlyCollection<PedidoItem> Itens => _itens.AsReadOnly();

    private Pedido()
    {
    }

    public static Pedido Criar(
        Guid lojaId,
        CanalPedido canal,
        string numero,
        TipoEntregaPedido tipo,
        SituacaoPagamentoPedido pagamento,
        IReadOnlyCollection<PedidoItem> itens,
        string? nomePlataforma = null,
        string? idExterno = null,
        Guid? clienteId = null,
        string? clienteNome = null,
        Guid? vendedorId = null,
        string? vendedorNome = null,
        string? telefone = null,
        string? endereco = null,
        string? observacao = null,
        decimal acrescimo = 0,
        decimal descontoExtra = 0,
        Guid? formaPagamentoId = null,
        string? formaPagamentoDescricao = null,
        Guid? saleId = null,
        string? ticket = null,
        Guid? cashRegisterId = null,
        Guid? id = null,
        bool levaMaquineta = false,
        MomentoPix momentoPix = MomentoPix.Nenhum,
        EstadoCobrancaPix cobrancaPix = EstadoCobrancaPix.SemCobranca,
        string? referenciaPix = null)
    {
        if (lojaId == Guid.Empty)
            throw new DomainException("Loja do pedido é obrigatória.");
        if (!Enum.IsDefined(canal))
            throw new DomainException("Canal do pedido é inválido.");
        if (!Enum.IsDefined(tipo))
            throw new DomainException("Tipo de entrega é inválido.");
        if (pagamento is not (SituacaoPagamentoPedido.Pendente or SituacaoPagamentoPedido.Pago))
            throw new DomainException("Pedido novo nasce pendente ou pago.");
        if (string.IsNullOrWhiteSpace(numero))
            throw new DomainException("Número do pedido é obrigatório.");
        if (itens.Count == 0)
            throw new DomainException("Pedido exige itens.");
        if (canal == CanalPedido.Outra && string.IsNullOrWhiteSpace(nomePlataforma))
            throw new DomainException("Informe o nome da plataforma.");
        if (tipo == TipoEntregaPedido.Entrega && string.IsNullOrWhiteSpace(endereco))
            throw new DomainException("Entrega exige endereço.");
        if (acrescimo < 0)
            throw new DomainException("Acréscimo não pode ser negativo.");
        if (pagamento == SituacaoPagamentoPedido.Pago && (saleId is null || saleId == Guid.Empty || string.IsNullOrWhiteSpace(ticket)))
            throw new DomainException("Pedido pago exige a venda e o ticket.");

        if (descontoExtra < 0)
            throw new DomainException("Desconto não pode ser negativo.");

        var subtotal = decimal.Round(itens.Sum(item => item.Quantity * item.UnitPrice), 2);
        var desconto = decimal.Round(itens.Sum(item => item.DiscountAmount) + descontoExtra, 2);
        acrescimo = decimal.Round(acrescimo, 2);
        var total = decimal.Round(subtotal - desconto + acrescimo, 2);
        if (total < 0)
            throw new DomainException("Total do pedido não pode ser negativo.");

        var agora = DateTime.UtcNow;
        var pedido = new Pedido
        {
            LojaId = lojaId,
            Canal = canal,
            NomePlataforma = Texto(nomePlataforma),
            IdExterno = Texto(idExterno),
            Numero = numero.Trim(),
            Status = StatusPedido.Recebido,
            TipoEntrega = tipo,
            ClienteId = Vazio(clienteId),
            ClienteNome = Texto(clienteNome),
            VendedorId = Vazio(vendedorId),
            VendedorNome = Texto(vendedorNome),
            Telefone = Texto(telefone),
            Endereco = Texto(endereco),
            Observacao = Texto(observacao),
            Subtotal = subtotal,
            Desconto = desconto,
            Acrescimo = acrescimo,
            Total = total,
            Pagamento = pagamento,
            SaleId = pagamento == SituacaoPagamentoPedido.Pago ? saleId : null,
            Ticket = pagamento == SituacaoPagamentoPedido.Pago ? ticket!.Trim() : null,
            CashRegisterId = Vazio(cashRegisterId),
            EnvioPendente = false,
            PendenteHub = false,
            LevaMaquineta = levaMaquineta,
            MomentoPix = momentoPix,
            CobrancaPix = cobrancaPix,
            ReferenciaPix = Texto(referenciaPix),
            CriadoEm = agora,
            UpdatedAt = agora
        };
        pedido.DefinirForma(formaPagamentoId, formaPagamentoDescricao);
        if (id is Guid informado && informado != Guid.Empty)
            pedido.AdotarId(informado);
        foreach (var item in itens)
            item.Vincular(pedido.Id);
        pedido._itens.AddRange(itens);
        return pedido;
    }

    public static string NumeroDe(Guid id)
    {
        if (id == Guid.Empty)
            throw new DomainException("Número do pedido exige o identificador.");
        return id.ToString("N")[..5].ToUpperInvariant();
    }

    public static string ProximoNumero(IEnumerable<string> existentes, int? indiceCiclo, int? diaCiclo)
    {
        var indice = indiceCiclo ?? 0;
        var dia = diaCiclo ?? 0;
        var comCiclo = indiceCiclo is not null && diaCiclo is not null;
        if (comCiclo && (indice < 1 || dia < 1))
            throw new DomainException("Ciclo do pedido é inválido.");
        if (!comCiclo && (indiceCiclo is not null || diaCiclo is not null))
            throw new DomainException("Ciclo do pedido é inválido.");

        var maior = 0;
        foreach (var numero in existentes)
        {
            if (!LerNumero(numero, out var sequencia, out var ciclo, out var diaDoNumero))
                continue;
            if (comCiclo)
            {
                if (ciclo != indice || diaDoNumero != dia)
                    continue;
            }
            else if (ciclo is not null)
            {
                continue;
            }

            if (sequencia > maior)
                maior = sequencia;
        }

        var proximo = maior + 1;
        if (proximo > 99_999_999)
            throw new DomainException("A sequência do pedido passou de oito dígitos.");

        var largura = proximo > 9_999_999 ? 8 : proximo > 999_999 ? 7 : 6;
        var texto = proximo.ToString(new string('0', largura));
        return comCiclo ? $"{texto}C{indice}-{dia}" : texto;
    }

    public static bool ConfereBusca(string numero, string busca)
    {
        var texto = busca.Trim();
        if (texto.Length is >= 4 and <= 8 && texto.All(Uri.IsHexDigit))
        {
            if (numero.StartsWith(texto, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!TentarBusca(texto, out _, out _, out _))
                return false;
        }

        if (!TentarBusca(busca, out var sequencia, out var ciclo, out var dia))
            return numero.Contains(texto, StringComparison.OrdinalIgnoreCase);

        if (!LerNumero(numero, out var sequenciaNumero, out var cicloNumero, out var diaNumero))
            return false;
        if (sequenciaNumero != sequencia)
            return false;
        if (ciclo is int cicloBusca && cicloNumero != cicloBusca)
            return false;
        if (dia is int diaBusca && diaNumero != diaBusca)
            return false;
        return true;
    }

    private static bool TentarBusca(string busca, out int sequencia, out int? ciclo, out int? dia)
    {
        sequencia = 0;
        ciclo = null;
        dia = null;
        var texto = busca.Trim();
        var match = NumeroBusca.Match(texto);
        if (!match.Success || !int.TryParse(match.Groups["seq"].Value, out sequencia) || sequencia < 1)
            return false;
        if (match.Groups["ciclo"].Success)
        {
            if (!int.TryParse(match.Groups["ciclo"].Value, out var indice) || indice < 1)
                return false;
            ciclo = indice;
        }

        if (match.Groups["dia"].Success)
        {
            if (!int.TryParse(match.Groups["dia"].Value, out var diaBusca) || diaBusca < 1)
                return false;
            dia = diaBusca;
        }

        return true;
    }

    private static bool LerNumero(string numero, out int sequencia, out int? ciclo, out int? dia)
        => TentarBusca(numero, out sequencia, out ciclo, out dia);

    private static readonly Regex NumeroBusca = new(
        @"^(?<seq>\d+)(?:[cC](?<ciclo>\d+)(?:-(?<dia>\d+))?)?$",
        RegexOptions.CultureInvariant);

    public StatusPedido? Proximo()
    {
        if (Status is StatusPedido.Cancelado or StatusPedido.Finalizado)
            return null;

        var trilha = Trilha();
        var indice = Array.IndexOf(trilha, Status);
        if (indice < 0 || indice + 1 >= trilha.Length)
            return null;

        return trilha[indice + 1];
    }

    public void Avancar()
    {
        var destino = Proximo()
            ?? throw new DomainException("Pedido encerrado não avança.");
        IrPara(destino);
    }

    public void IrPara(StatusPedido destino)
    {
        if (destino == StatusPedido.Cancelado)
            throw new DomainException("Cancelamento pede motivo.");
        if (Status is StatusPedido.Cancelado or StatusPedido.Finalizado)
            throw new DomainException("Pedido encerrado não muda de status.");

        var trilha = Trilha();
        var atual = Array.IndexOf(trilha, Status);
        var alvo = Array.IndexOf(trilha, destino);
        if (alvo < 0)
            throw new DomainException("Esse status não cabe neste tipo de entrega.");
        if (alvo <= atual)
            throw new DomainException("O status só anda para a frente.");

        Status = destino;
        if (destino == StatusPedido.Finalizado && FinalizadoEm is null)
            FinalizadoEm = DateTime.UtcNow;
        Tocar();
    }

    public void AdotarFinalizadoEm(DateTime instante)
        => FinalizadoEm = DateTime.SpecifyKind(instante, DateTimeKind.Utc);

    public void Cancelar(string motivo)
    {
        if (Status == StatusPedido.Finalizado)
            throw new DomainException("Pedido finalizado não pode ser cancelado por aqui.");
        if (Status == StatusPedido.Cancelado)
            throw new DomainException("Pedido já foi cancelado.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("Motivo do cancelamento é obrigatório.");

        Status = StatusPedido.Cancelado;
        MotivoCancelamento = motivo.Trim();
        if (Pagamento == SituacaoPagamentoPedido.Pago)
            Pagamento = SituacaoPagamentoPedido.Estornado;
        Tocar();
    }

    public void InformarForma(Guid? formaPagamentoId, string? descricao)
    {
        if (Status == StatusPedido.Cancelado)
            throw new DomainException("Pedido cancelado não recebe forma.");
        if (Pagamento == SituacaoPagamentoPedido.Pago)
            throw new DomainException("Pedido pago não troca a forma.");

        DefinirForma(formaPagamentoId, descricao);
        Tocar();
    }

    public void MarcarPago(Guid saleId, string ticket, Guid? formaPagamentoId, string? formaDescricao, Guid? cashRegisterId)
    {
        if (Status == StatusPedido.Cancelado)
            throw new DomainException("Pedido cancelado não recebe venda.");
        if (Pagamento == SituacaoPagamentoPedido.Pago)
            throw new DomainException("Pedido já está pago.");
        if (saleId == Guid.Empty || string.IsNullOrWhiteSpace(ticket))
            throw new DomainException("Pedido pago exige a venda e o ticket.");

        SaleId = saleId;
        Ticket = ticket.Trim();
        Pagamento = SituacaoPagamentoPedido.Pago;
        if (cashRegisterId is Guid caixa && caixa != Guid.Empty)
            CashRegisterId = caixa;
        if (formaPagamentoId is Guid forma && forma != Guid.Empty)
            DefinirForma(forma, formaDescricao);
        Tocar();
    }

    public void AtualizarCobranca(EstadoCobrancaPix estado, string? referencia)
    {
        if (CobrancaPix == EstadoCobrancaPix.Recebido && estado != EstadoCobrancaPix.Recebido)
            return;

        CobrancaPix = estado;
        if (!string.IsNullOrWhiteSpace(referencia))
            ReferenciaPix = referencia.Trim();
        Tocar();
    }

    public void ReterNoHub()
    {
        PendenteHub = true;
        ErroHub = null;
    }

    public void RegistrarRecusaHub(string mensagem)
    {
        PendenteHub = true;
        var texto = string.IsNullOrWhiteSpace(mensagem) ? "Pedido não gravado." : mensagem.Trim();
        ErroHub = texto.Length <= 240 ? texto : texto[..240];
    }

    public void ConfirmarNoHub()
    {
        PendenteHub = false;
        ErroHub = null;
    }

    public void ConferirAtualizacao(DateTime lida)
    {
        var gravada = DateTime.SpecifyKind(UpdatedAt, DateTimeKind.Utc);
        var recebida = DateTime.SpecifyKind(lida, DateTimeKind.Utc);
        if (gravada > recebida.AddMilliseconds(500))
            throw new DomainException("O pedido foi atualizado em outra tela. Recarregue a linha.");
    }

    public static StatusPedido? CorteAlteracao(StatusPedido? valor)
        => valor is StatusPedido status
            && status is StatusPedido.Aceito or StatusPedido.EmPreparo or StatusPedido.Pronto or StatusPedido.SaiuParaEntrega
            ? status
            : null;

    public static bool AceitaItens(SituacaoPagamentoPedido pagamento, StatusPedido status, StatusPedido? limite)
    {
        if (pagamento != SituacaoPagamentoPedido.Pendente)
            return false;
        if (status is StatusPedido.Finalizado or StatusPedido.Cancelado)
            return false;
        var corte = CorteAlteracao(limite);
        return corte is null || status < corte.Value;
    }

    public void ExigirAlteracao(StatusPedido? limite)
    {
        if (Pagamento != SituacaoPagamentoPedido.Pendente)
            throw new DomainException("Pedido pago não pode ser alterado.");
        if (Status == StatusPedido.Finalizado)
            throw new DomainException("Pedido finalizado não pode ser alterado.");
        if (Status == StatusPedido.Cancelado)
            throw new DomainException("Pedido cancelado não pode ser alterado.");
        var corte = CorteAlteracao(limite);
        if (corte is StatusPedido status && Status >= status)
            throw new DomainException($"Pedido {PedidoTexto.Status(Status).ToLowerInvariant()} não pode ser alterado.");
    }

    public void SubstituirItens(
        IReadOnlyCollection<PedidoItem> itens,
        decimal descontoExtra,
        decimal acrescimo,
        StatusPedido? limite)
    {
        ExigirAlteracao(limite);
        if (itens.Count == 0)
            throw new DomainException("Pedido exige itens.");
        if (descontoExtra < 0)
            throw new DomainException("Desconto não pode ser negativo.");
        if (acrescimo < 0)
            throw new DomainException("Acréscimo não pode ser negativo.");

        var subtotal = decimal.Round(itens.Sum(item => item.Quantity * item.UnitPrice), 2);
        var desconto = decimal.Round(itens.Sum(item => item.DiscountAmount) + descontoExtra, 2);
        acrescimo = decimal.Round(acrescimo, 2);
        var total = decimal.Round(subtotal - desconto + acrescimo, 2);
        if (total < 0)
            throw new DomainException("Total do pedido não pode ser negativo.");

        foreach (var item in itens)
            item.Vincular(Id);

        _itens.Clear();
        _itens.AddRange(itens);
        Subtotal = subtotal;
        Desconto = desconto;
        Acrescimo = acrescimo;
        Total = total;
        Tocar();
    }

    public void DefinirEntrega(TipoEntregaPedido tipo, string? endereco, string? telefone, string? observacao, string? clienteNome)
    {
        if (tipo == TipoEntregaPedido.Entrega && string.IsNullOrWhiteSpace(endereco))
            throw new DomainException("Entrega exige endereço.");
        if (tipo == TipoEntregaPedido.Retirada && Status == StatusPedido.SaiuParaEntrega)
            throw new DomainException("Pedido saiu para entrega e não volta para retirada.");

        TipoEntrega = tipo;
        Endereco = Texto(endereco);
        Telefone = Texto(telefone);
        Observacao = Texto(observacao);
        if (ClienteId is null)
            ClienteNome = Texto(clienteNome);
        Tocar();
    }

    public string RotuloCanal()
        => Canal == CanalPedido.Outra
            ? NomePlataforma ?? "Outra"
            : PedidoTexto.Canal(Canal);

    private StatusPedido[] Trilha()
        => TipoEntrega == TipoEntregaPedido.Entrega
            ? [StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.SaiuParaEntrega, StatusPedido.Finalizado]
            : [StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.Finalizado];

    private void DefinirForma(Guid? formaPagamentoId, string? descricao)
    {
        if (formaPagamentoId is null || formaPagamentoId == Guid.Empty)
        {
            FormaPagamentoId = null;
            FormaPagamentoDescricao = Texto(descricao);
            return;
        }

        FormaPagamentoId = formaPagamentoId;
        FormaPagamentoDescricao = Texto(descricao);
    }

    private void Tocar()
    {
        UpdatedAt = DateTime.UtcNow;
        if (PendenteHub)
            ErroHub = null;
    }

    private static Guid? Vazio(Guid? id) => id is null || id == Guid.Empty ? null : id;

    private static string? Texto(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

public class PedidoItem : Entity
{
    public Guid PedidoId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public string ProductSku { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public string? Observacao { get; private set; }

    private PedidoItem()
    {
    }

    public static PedidoItem Criar(
        Guid productId,
        string productName,
        string productSku,
        decimal quantity,
        decimal unitPrice,
        decimal discountAmount = 0,
        string? observacao = null)
    {
        if (productId == Guid.Empty)
            throw new DomainException("Produto do pedido é obrigatório.");
        if (string.IsNullOrWhiteSpace(productName))
            throw new DomainException("Nome do item é obrigatório.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");
        if (unitPrice < 0)
            throw new DomainException("Preço do item não pode ser negativo.");

        unitPrice = decimal.Round(unitPrice, 2);
        discountAmount = decimal.Round(discountAmount, 2);
        if (discountAmount < 0)
            throw new DomainException("Desconto do item não pode ser negativo.");
        if (discountAmount > decimal.Round(quantity * unitPrice, 2))
            throw new DomainException("Desconto do item não pode passar do valor da linha.");

        return new PedidoItem
        {
            ProductId = productId,
            ProductName = productName.Trim(),
            ProductSku = string.IsNullOrWhiteSpace(productSku) ? string.Empty : productSku.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            DiscountAmount = discountAmount,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim()
        };
    }

    public decimal Subtotal => decimal.Round(Quantity * UnitPrice - DiscountAmount, 2);

    internal void Vincular(Guid pedidoId) => PedidoId = pedidoId;
}

public static class PedidoTexto
{
    public static string Status(StatusPedido status) => status switch
    {
        StatusPedido.Recebido => "Recebido",
        StatusPedido.Aceito => "Aceito",
        StatusPedido.EmPreparo => "Em preparo",
        StatusPedido.Pronto => "Pronto",
        StatusPedido.SaiuParaEntrega => "Saiu para entrega",
        StatusPedido.Finalizado => "Finalizado",
        StatusPedido.Cancelado => "Cancelado",
        _ => status.ToString()
    };

    public static string Canal(CanalPedido canal) => canal switch
    {
        CanalPedido.Loja => "Loja",
        CanalPedido.PreVenda => "Pré-venda",
        CanalPedido.IFood => "iFood",
        CanalPedido.Food99 => "99Food",
        CanalPedido.ZeDelivery => "Zé Delivery",
        CanalPedido.WhatsApp => "WhatsApp",
        CanalPedido.Outra => "Outra",
        _ => canal.ToString()
    };

    public static string Tipo(TipoEntregaPedido tipo)
        => tipo == TipoEntregaPedido.Retirada ? "Retirada" : "Entrega";

    public static string TempoNaGrade(StatusPedido status, DateTime criadoEm, DateTime? finalizadoEm)
    {
        if (status == StatusPedido.Finalizado && finalizadoEm is DateTime fim)
            return "levou " + Duracao(criadoEm, fim);
        return Idade(criadoEm);
    }

    private static string Idade(DateTime criadoEm)
    {
        var minutos = Minutos(criadoEm, DateTime.UtcNow);
        if (minutos < 1)
            return "agora";
        if (minutos < 60)
            return $"há {minutos} min";
        return $"há {minutos / 60} h";
    }

    private static string Duracao(DateTime criadoEm, DateTime finalizadoEm)
    {
        var minutos = Minutos(criadoEm, finalizadoEm);
        if (minutos < 1)
            return "menos de 1 min";
        if (minutos < 60)
            return $"{minutos} min";
        var resto = minutos % 60;
        return resto == 0 ? $"{minutos / 60} h" : $"{minutos / 60} h {resto} min";
    }

    private static int Minutos(DateTime inicio, DateTime fim)
        => (int)Math.Max(0, (Utc(fim) - Utc(inicio)).TotalMinutes);

    private static DateTime Utc(DateTime instante)
        => DateTime.SpecifyKind(instante, DateTimeKind.Utc);

    public static string Cobranca(MomentoPix momento, EstadoCobrancaPix estado) => estado switch
    {
        EstadoCobrancaPix.Recebido => "PIX recebido no banco",
        EstadoCobrancaPix.Aguardando => "PIX aguardando",
        EstadoCobrancaPix.Expirado => "PIX expirado",
        _ => momento switch
        {
            MomentoPix.NoAto => "PIX no ato",
            MomentoPix.Agora => "PIX aguardando",
            _ => ""
        }
    };

    public static string Pagamento(SituacaoPagamentoPedido pagamento) => pagamento switch
    {
        SituacaoPagamentoPedido.Pago => "Pago",
        SituacaoPagamentoPedido.Estornado => "Estornado",
        _ => "Pendente"
    };
}
