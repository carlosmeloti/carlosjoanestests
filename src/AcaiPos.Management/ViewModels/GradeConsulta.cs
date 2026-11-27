using System.Collections.ObjectModel;
using AcaiPos.Management.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public sealed partial class GradeConsulta : ObservableObject
{
    public const int Tamanho = 20;
    private readonly Func<Task> _carregar;

    public GradeConsulta(Func<Task> carregar) => _carregar = carregar;

    public ObservableCollection<PageNumber> Paginas { get; } = [];

    public int Pagina { get; private set; } = 1;

    public string? Termo { get; private set; }

    public string? Campo { get; private set; }

    public bool Ativa { get; private set; }

    [ObservableProperty]
    private int _totalPaginas = 1;

    [ObservableProperty]
    private bool _podeAnterior;

    [ObservableProperty]
    private bool _podeProxima;

    [ObservableProperty]
    private string _vazio = "Use Pesquisar ou Listar todos.";

    public string Rotulo => $"{Tamanho} por página";

    public void Iniciar(string? termo, string? campo)
    {
        Ativa = true;
        Termo = string.IsNullOrWhiteSpace(termo) ? null : termo.Trim();
        Campo = string.IsNullOrWhiteSpace(campo) ? null : campo;
        Pagina = 1;
    }

    public void Limpar()
    {
        Ativa = false;
        Termo = null;
        Campo = null;
        Pagina = 1;
        TotalPaginas = 1;
        PodeAnterior = false;
        PodeProxima = false;
        Vazio = "Use Pesquisar ou Listar todos.";
        Paginas.Clear();
    }

    public void Aplicar(int total, int pagina)
    {
        var paginas = total <= 0 ? 1 : (int)Math.Ceiling(total / (double)Tamanho);
        TotalPaginas = Math.Max(1, paginas);
        Pagina = pagina < 1 ? 1 : pagina;
        if (Pagina > TotalPaginas)
            Pagina = TotalPaginas;

        PodeAnterior = Ativa && Pagina > 1;
        PodeProxima = Ativa && Pagina < TotalPaginas;
        Vazio = "Nenhum resultado.";
        Paginas.Clear();
        foreach (var numero in Visiveis())
        {
            Paginas.Add(new PageNumber
            {
                Number = numero,
                IsCurrent = numero == Pagina,
                SelectCommand = IrParaCommand
            });
        }
    }

    [RelayCommand]
    private Task Anterior()
    {
        if (!Ativa || Pagina <= 1)
            return Task.CompletedTask;

        Pagina--;
        return _carregar();
    }

    [RelayCommand]
    private Task Proxima()
    {
        if (!Ativa || Pagina >= TotalPaginas)
            return Task.CompletedTask;

        Pagina++;
        return _carregar();
    }

    [RelayCommand]
    private Task IrPara(object? parameter)
    {
        if (!Ativa || !int.TryParse(parameter?.ToString(), out var pagina))
            return Task.CompletedTask;
        if (pagina < 1 || pagina > TotalPaginas || pagina == Pagina)
            return Task.CompletedTask;

        Pagina = pagina;
        return _carregar();
    }

    private IEnumerable<int> Visiveis()
    {
        if (TotalPaginas <= 7)
            return Enumerable.Range(1, TotalPaginas);

        var inicio = Math.Max(1, Pagina - 3);
        var fim = Math.Min(TotalPaginas, inicio + 6);
        inicio = Math.Max(1, fim - 6);
        return Enumerable.Range(inicio, fim - inicio + 1);
    }
}
