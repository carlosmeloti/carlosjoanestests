using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace AcaiPos.Management.Models;

public enum SearchField
{
    Id,
    Name,
    Cpf
}

public enum PesquisaEntidade
{
    Cliente,
    Produto,
    Fornecedor,
    Categoria,
    Usuario
}

public sealed class PesquisaSchema
{
    public required PesquisaEntidade Entidade { get; init; }

    public required string Label { get; init; }

    public required bool SupportsDocument { get; init; }

    public required string DocumentoRotulo { get; init; }

    public required IReadOnlyList<string> Headers { get; init; }

    public override string ToString() => Label;
}

public sealed class ResultRow : INotifyPropertyChanged
{
    private bool _selecionada;

    public bool Selecionada
    {
        get => _selecionada;
        set
        {
            if (_selecionada == value)
                return;

            _selecionada = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propriedade = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propriedade));

    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Document { get; init; }

    public required string C0 { get; init; }

    public required string C1 { get; init; }

    public required string C2 { get; init; }

    public required string C3 { get; init; }

    public required string C4 { get; init; }
}

public sealed class PageNumber
{
    public int Number { get; init; }

    public bool IsCurrent { get; init; }

    public ICommand? SelectCommand { get; init; }
}

public sealed class MenuEntry
{
    public required string Title { get; init; }

    public string? Acao { get; init; }

    public IReadOnlyList<MenuEntry> Filhos { get; init; } = [];
}

public sealed class TopMenu
{
    public required string Title { get; init; }

    public required IReadOnlyList<MenuEntry> Items { get; init; }
}
