namespace AcaiPos.Management.Models;

public static class CampoConsulta
{
    public static string ParaApi(SearchField campo) => campo switch
    {
        SearchField.Id => "id",
        SearchField.Cpf => "documento",
        _ => "nome"
    };
}
