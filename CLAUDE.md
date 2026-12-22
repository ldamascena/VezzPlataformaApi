# Vezz

Sistema de pedidos e agendamentos para estabelecimentos em geral. Backend em Minimal API (.NET 10) com PostgreSQL e EF Core. Clean Architecture + Vertical Slice + DDD.

## Comandos
- Compilar: `dotnet build`
- Testar: `dotnet test` (usa o PostgreSQL local, em bancos temporários; precisa de `Postgres:ConnectionString`)
- Tudo em container: copiar `.env.example` para `.env`, preencher e rodar `docker compose up --build` (API em `http://localhost:8080`)
- Rodar local: `dotnet run --project src/Vezz.Api` (`http://localhost:5080/scalar`). Precisa de um PostgreSQL e de:
  - `dotnet user-secrets set "Jwt:Key" "<32+ caracteres>" --project src/Vezz.Api`
  - Admin inicial: `Admin:Email` e `Admin:Senha`, pelo mesmo comando
  - `Postgres:ConnectionString` = `Host=localhost;Port=5432;Username=<usuario>;Password=<senha>` (usuário que possa criar bancos), pelo mesmo comando
- Nova migração: `dotnet tool restore` e `dotnet ef migrations add <Nome> --context <PlataformaDbContext|EmpresaDbContext> --project src/Vezz.Infrastructure --output-dir Persistence/Migracoes/<Plataforma|Empresa>`

## Camadas
| Projeto | Conteúdo | Pode depender de |
|---|---|---|
| `src/Vezz.Domain` | entidades, value objects, erros, `Result` | nada |
| `src/Vezz.Application` | um handler por caso de uso, `IPlataformaContext`, `IEmpresaContext`, abstrações | Domain (e `Microsoft.EntityFrameworkCore`) |
| `src/Vezz.Infrastructure` | contexts, mapeamento e migrações do EF, JWT, hash, retry, health check | Application |
| `src/Vezz.Api` | módulos Carter, requests, validadores, políticas, middlewares | Application, Infrastructure |

## Multiempresa
- Banco central (`vezz_plataforma`): empresas, usuários e contas de cliente, via `IPlataformaContext`.
- Um banco por empresa (`vezz_{Empresa.NomeBanco}`, ex.: `vezz_studio_bela_4f9a2c`; o nome é gerado no cadastro e nunca muda): dados do negócio, via `IEmpresaContextFactory.Para(empresaId)`, sempre com `await using`.
- Em rotas de empresa, o `empresaId` vem do token (`User.EmpresaId()`), nunca da rota, query ou corpo.
- Única exceção: `/minha-conta/empresas/{empresaId}` (app do cliente). Ali o handler passa por `AcessoAoSalao` e só acessa o registro cujo id é o da própria conta.
- Grupos de rotas de empresa usam `Politicas.Empresa` e `EmpresaAtivaFilter`.

## Convenções
- Vertical slice: `Application/<Funcionalidade>/<CasoDeUso>/` e `Vezz.Api/Features/<Funcionalidade>/`.
- Endpoints em módulos Carter (`ICarterModule`), com `MapGroup` e `TypedResults`, sob `/api/v{version}`.
- Handlers são classes comuns registradas em `AddApplication()`. Sem MediatR.
- Handlers usam os contexts diretamente. Sem repository.
- Mapeamento manual, por métodos de extensão. Sem AutoMapper.
- Validação manual: `IValidador<T>` + `.Validar<T>()`, com registro no `Program.cs`. Regras de negócio também ficam no Domain.
- Falhas esperadas retornam `Result`, convertido com `ParaProblema()`. Erros HTTP são sempre ProblemDetails.
- Entidades herdam `Entidade` (`CriadoEm`, `CriadoPor`, `AtualizadoEm`, `AtualizadoPor`, `ExcluidoEm`), com setters privados.
- Banco: tabelas no plural e colunas em snake_case, mapeadas em `PlataformaDbContext` e `EmpresaDbContext`; sem atributos no Domain. Mudou o mapeamento, gere uma migração.
- Chave com nome próprio (`clienteId`, `pedidoId`...): texto no Domain, `uuid` (v7) no banco. Configure com `Entidade(...)` e `ComoUuid()`. `Chave` é só para código genérico.
- Agendamento avulso (`POST /minha-empresa/agendamentos`): o dono informa o profissional; o `Profissional` só agenda para si (omitir o id assume o dele; outro id → 403). `pedidoId == null` indica agendamento de balcão.
- Agenda: horários em UTC, em múltiplos de 5 minutos. A sobreposição é impedida por restrição de exclusão no banco; `pedido_id` é único.
- Consultas já ignoram excluídos (filtro global); quem precisa deles usa `IgnoreQueryFilters()`. Leitura sem alteração usa `AsNoTracking()`. A auditoria é preenchida no `SaveChangesAsync`.
- Excluir é lógico: `entidade.Excluir()` seguido de `SaveChangesAsync`. Nunca `Remove`.
- Gravações simultâneas no mesmo registro falham (`xmin`) e viram 409; trate `DbUpdateConcurrencyException` só quando houver resposta melhor.
- Enums gravados no banco têm número explícito.
- Retry (`ILeituraResiliente`) somente em leituras.
- Perfis: `AdminPlataforma`, `Dono`, `Profissional` (em `Usuario`) e `Cliente` (em `ContaCliente`, token sem empresa).
- Alergia é dado de saúde: exige consentimento, não vai em listagem nem em log.
- Segredos em user-secrets ou `.env`, nunca no `appsettings.json`.
- Versões de pacotes só em `Directory.Packages.props`.
- Logs com propriedades nomeadas (`{EmpresaId}`), sem interpolação.
