namespace AcaiPos.Domain.Cashback;

public static class CashbackCalculo
{
    public static decimal Dinheiro(decimal valor)
        => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);

    public static decimal BaseElegivel(decimal subtotal, decimal descontoComercial, decimal cashback)
        => Math.Max(0, Dinheiro(subtotal - descontoComercial - cashback));

    public static decimal Concessao(decimal baseElegivel, decimal percentual, decimal minimoCompra, decimal? teto)
    {
        if (baseElegivel < minimoCompra)
            return 0;

        var valor = Dinheiro(baseElegivel * percentual / 100m);
        if (teto is decimal limite && valor > limite)
            valor = Dinheiro(limite);
        return valor < 0.01m ? 0 : valor;
    }

    public static decimal MaximoResgate(
        decimal disponivel,
        decimal subtotal,
        decimal descontoComercial,
        decimal percentualMaximo,
        decimal minimoCompra)
    {
        var mercadoria = Math.Max(0, Dinheiro(subtotal - descontoComercial));
        if (mercadoria < minimoCompra || disponivel <= 0 || percentualMaximo <= 0)
            return 0;

        var limite = Dinheiro(mercadoria * percentualMaximo / 100m);
        var maximo = disponivel < limite ? disponivel : limite;
        if (maximo > mercadoria)
            maximo = mercadoria;
        return maximo < 0.01m ? 0 : Dinheiro(maximo);
    }
}
