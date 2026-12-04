# Arquitetura do Vezz

## 1. Visão geral: quem fala com quem

Os front-ends (CRMs e aplicativo) ainda não existem. Hoje a API é usada pelo Scalar e pelos testes.

```mermaid
flowchart LR
    admin["CRM geral<br/>AdminPlataforma"]
    crm["CRM da empresa<br/>Dono e Profissional"]
    app["App do cliente<br/>Cliente"]

    subgraph api["API (/api/v1)"]
        r0["/auth"]
        r1["/empresas"]
        r2["/minha-empresa/..."]
        r3["/clientes/auth<br/>/minha-conta"]
        r4["/minha-conta/empresas/{empresaId}"]
    end

    subgraph pg["PostgreSQL"]
        central[("vezz_plataforma<br/>banco central")]
        e1[("vezz_studio_bela_4f9a2c")]
        e2[("vezz_barbearia_x_9c01de")]
    end

    admin --> r0 & r1
    crm --> r0 & r2
    app --> r3 & r4

    r0 --> central
    r1 --> central
    r1 -- "cria o banco no cadastro" --> e1
    r2 -- "empresaId vem do token" --> e1
    r2 --> central
    r3 --> central
    r4 -- "confere se a empresa está ativa" --> central
    r4 -- "empresaId vem da URL" --> e2
```

## 2. Camadas do código

As setas significam "depende de".

```mermaid
flowchart TD
    Api["Vezz.Api<br/>módulos Carter, validadores, políticas, middlewares"]
    Infra["Vezz.Infrastructure<br/>DbContexts, migrações, JWT, hash, retry"]
    App["Vezz.Application<br/>um handler por caso de uso"]
    Domain["Vezz.Domain<br/>entidades, regras, Result"]

    Api --> App
    Api --> Infra
    Infra --> App
    App --> Domain
```

Caminho de uma requisição:

```mermaid
flowchart LR
    req(["Requisição"]) --> mid["Middlewares<br/>log, cabeçalhos, erros"]
    mid --> seg["Autenticação JWT<br/>rate limit<br/>autorização"]
    seg --> mod["Módulo Carter<br/>filtros e validador"]
    mod --> han["Handler"]
    han --> dom["Entidade<br/>regra de negócio"]
    han --> ctx["IPlataformaContext<br/>IEmpresaContext"]
    ctx --> db[("PostgreSQL")]
```

## 3. Banco central (`vezz_plataforma`)

```mermaid
erDiagram
    empresas |o--o{ usuarios : "tem"

    empresas {
        uuid empresa_id PK
        string documento UK "CPF ou CNPJ"
        string nome_fantasia
        string nome_banco UK "gerado do nome fantasia"
        string tipo_pessoa
        json pessoa_fisica_ou_juridica
        string endereco "em colunas, com GPS opcional"
        string segmentos "lista"
        int status "ativa ou suspensa"
    }
    usuarios {
        uuid usuario_id PK
        uuid empresa_id FK "vazio no Admin"
        string email UK
        string senha_hash
        string perfil "AdminPlataforma, Dono, Profissional"
        bool ativo
    }
    contas_cliente {
        uuid conta_cliente_id PK
        string telefone UK
        string senha_hash
        string nome
        bool telefone_verificado
    }
```

## 4. Banco de cada empresa (`vezz_{nome_banco}`)

```mermaid
erDiagram
    clientes ||--o{ pedidos : "faz"
    servicos ||--o{ pedidos : "é pedido em"
    clientes ||--o{ agendamentos : "tem"
    servicos ||--o{ agendamentos : "é marcado em"
    pedidos |o--o| agendamentos : "vira"

    configuracoes {
        uuid configuracao_id PK "uma linha por empresa"
        bool emite_nota_fiscal
        bool aceita_agendamento_online
        json sinal
        json agenda "antecedência, encaixe, aviso, fuso"
        json cancelamento
        json horarios
    }
    clientes {
        uuid cliente_id PK
        uuid conta_cliente_id "vazio no cadastro de balcão"
        string nome
        string telefone
        string alergias "exige consentimento"
        string observacoes
    }
    servicos {
        uuid servico_id PK
        string nome
        string segmento
        decimal preco
        int duracao_minutos
        bool ativo
    }
    pedidos {
        uuid pedido_id PK
        uuid cliente_id FK
        uuid servico_id FK
        uuid profissional_id "opcional"
        uuid agendamento_id "preenchido no aceite"
        datetime inicio_desejado
        int status
    }
    agendamentos {
        uuid agendamento_id PK
        uuid cliente_id FK
        uuid servico_id FK
        uuid pedido_id FK "único e opcional"
        uuid profissional_id
        datetime inicio
        datetime fim
        int status
    }
```

Pedidos e agendamentos guardam uma cópia do nome e do preço do serviço, para o histórico não mudar quando o serviço mudar.

Todas as tabelas, nos dois bancos, têm `criado_em`, `criado_por`, `atualizado_em`, `atualizado_por` e `excluido_em` (exclusão lógica).

## 5. Ligações entre os dois bancos

O PostgreSQL não faz chave estrangeira entre bancos. Estas ligações são garantidas só pelo código.

```mermaid
flowchart LR
    subgraph central["vezz_plataforma"]
        U["usuarios"]
        C["contas_cliente"]
        E["empresas"]
    end
    subgraph empresa["vezz_{nome_banco}"]
        CL["clientes"]
        P["pedidos"]
        A["agendamentos"]
    end

    E -. "nome_banco" .-> empresa
    CL -. "conta_cliente_id" .-> C
    P -. "profissional_id" .-> U
    A -. "profissional_id" .-> U
```

Quando o cliente se vincula pelo app, o `cliente_id` no salão é o mesmo id da conta dele.

## 6. Do pedido ao agendamento

```mermaid
sequenceDiagram
    actor Cliente
    actor Salao as Salão
    participant API
    participant Central as vezz_plataforma
    participant Empresa as Banco da empresa

    Cliente->>API: solicita um pedido
    API->>Central: a empresa existe e está ativa?
    API->>Empresa: confere regras e grava o pedido (Pendente)
    Salao->>API: aceita o pedido, escolhendo o profissional
    API->>Empresa: grava agendamento e pedido na mesma transação
    alt horário livre
        API-->>Salao: 200 com o agendamento
    else mesmo profissional já ocupado
        Empresa-->>API: restrição de exclusão
        API-->>Salao: 409
    end
```

O salão também pode criar um agendamento direto, sem pedido.

Estados do pedido:

```mermaid
stateDiagram-v2
    [*] --> Pendente
    Pendente --> Aceito
    Pendente --> Recusado
    Pendente --> Cancelado
```

Estados do agendamento:

```mermaid
stateDiagram-v2
    [*] --> Marcado
    Marcado --> Concluido
    Marcado --> Cancelado
    Marcado --> NaoCompareceu
```
