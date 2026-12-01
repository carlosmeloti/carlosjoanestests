using System.Windows.Input;
using AcaiPos.Management.Models;

namespace AcaiPos.Management.Controls;

public partial class BarraPesquisa : ContentView
{
    public static readonly BindableProperty TermoProperty = BindableProperty.Create(
        nameof(Termo),
        typeof(string),
        typeof(BarraPesquisa),
        string.Empty,
        BindingMode.TwoWay);

    public static readonly BindableProperty CampoProperty = BindableProperty.Create(
        nameof(Campo),
        typeof(SearchField),
        typeof(BarraPesquisa),
        SearchField.Name,
        BindingMode.TwoWay);

    public static readonly BindableProperty DocumentoHabilitadoProperty = BindableProperty.Create(
        nameof(DocumentoHabilitado),
        typeof(bool),
        typeof(BarraPesquisa),
        false);

    public static readonly BindableProperty RotuloDocumentoProperty = BindableProperty.Create(
        nameof(RotuloDocumento),
        typeof(string),
        typeof(BarraPesquisa),
        "CPF");

    public static readonly BindableProperty PesquisarCommandProperty = BindableProperty.Create(
        nameof(PesquisarCommand),
        typeof(ICommand),
        typeof(BarraPesquisa));

    public static readonly BindableProperty ListarTodosCommandProperty = BindableProperty.Create(
        nameof(ListarTodosCommand),
        typeof(ICommand),
        typeof(BarraPesquisa));

    public static readonly BindableProperty LarguraTermoProperty = BindableProperty.Create(
        nameof(LarguraTermo),
        typeof(double),
        typeof(BarraPesquisa),
        -1d);

    public Entry TermoEntrada => TermoBusca;

    public BarraPesquisa()
    {
        InitializeComponent();
        RadioButtonGroup.SetGroupName(Radios, "pesquisa-" + Guid.NewGuid().ToString("N"));
    }

    public string Termo
    {
        get => (string)GetValue(TermoProperty);
        set => SetValue(TermoProperty, value);
    }

    public SearchField Campo
    {
        get => (SearchField)GetValue(CampoProperty);
        set => SetValue(CampoProperty, value);
    }

    public bool DocumentoHabilitado
    {
        get => (bool)GetValue(DocumentoHabilitadoProperty);
        set => SetValue(DocumentoHabilitadoProperty, value);
    }

    public string RotuloDocumento
    {
        get => (string)GetValue(RotuloDocumentoProperty);
        set => SetValue(RotuloDocumentoProperty, value);
    }

    public ICommand? PesquisarCommand
    {
        get => (ICommand?)GetValue(PesquisarCommandProperty);
        set => SetValue(PesquisarCommandProperty, value);
    }

    public ICommand? ListarTodosCommand
    {
        get => (ICommand?)GetValue(ListarTodosCommandProperty);
        set => SetValue(ListarTodosCommandProperty, value);
    }

    public double LarguraTermo
    {
        get => (double)GetValue(LarguraTermoProperty);
        set => SetValue(LarguraTermoProperty, value);
    }
}
