---
name: Swagger no Hub
overview: O AcaiPos.Hub passa a servir o documento OpenAPI e a Swagger UI no mesmo pacote que a AcaiPos.Api já usa, sem autenticação, porque as rotas do hub são abertas.
todos:
  - id: pacote-swagger
    content: Referenciar Swashbuckle.AspNetCore 10.3.1 no AcaiPos.Hub
    status: completed
  - id: pipeline
    content: Registrar Swagger e Swagger UI no Program.cs e abrir /swagger no launchSettings
    status: completed
isProject: false
---

# Swagger UI no Hub

O [AcaiPos.Hub](src/AcaiPos.Hub/Program.cs) sobe só os controllers. A [AcaiPos.Api](src/AcaiPos.Api/Program.cs) já documenta as rotas com `Swashbuckle.AspNetCore` 10.3.1. O hub repete esse registro, sem o esquema Bearer: `HubController` não exige token.

Em [AcaiPos.Hub.csproj](src/AcaiPos.Hub/AcaiPos.Hub.csproj), acrescentar o pacote `Swashbuckle.AspNetCore` versão 10.3.1.

Em `Program.cs`, antes de `Build`:

- `AddEndpointsApiExplorer()`
- `AddSwaggerGen` com um documento `v1`, título **AcaiPos Hub**, descrevendo catálogo, pessoas, sessão e orçamentos

Depois de `Build`, antes de `MapControllers`:

- `UseSwagger()`
- `UseSwaggerUI` apontando para `/swagger/v1/swagger.json`, título **AcaiPos Hub**

A UI fica em `/swagger` em qualquer ambiente, como na API. Em [launchSettings.json](src/AcaiPos.Hub/Properties/launchSettings.json), `launchUrl` passa a ser `swagger`, para o navegador abrir a UI ao iniciar o projeto (hoje `https://localhost:51541` e `http://localhost:51542`).
