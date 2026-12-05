---
name: recomendacoes-projeto
description: Recomendações do autor sobre o que será feito no projeto Vezz (antes chamado TarefasApi). Use sempre antes de planejar, criar ou alterar funcionalidades, endpoints, modelos, acesso ao banco de dados ou testes neste projeto, e quando perguntarem quais são os próximos passos, mesmo que as recomendações não sejam mencionadas.
---

# Recomendações do projeto

Antes de planejar ou implementar algo, leia as recomendações abaixo e siga as que se aplicam à tarefa. Se um pedido contrariar uma delas, avise antes de continuar. Ignore as seções que ainda estiverem vazias.

As convenções gerais de código ficam no `CLAUDE.md`; não as repita aqui.

## O que vou fazer
O Vezz é um sistema de pedidos e agendamentos para estabelecimentos em geral, com:
- um CRM geral, controlado por mim, para as empresas contratantes;
- um CRM para cada empresa, com funções diferentes do geral;
- um aplicativo para cada empresa, com pedido de serviços e agendamentos.

Parte das funções é escolhida por quem contrata (ex.: emitir nota fiscal). O desenvolvimento é feito devagar, uma etapa por vez.

- [x] 1. Empresas, usuários, configurações e um banco por empresa (feito e testado)
- [ ] 2. Serviços (feito e testado) e profissionais (hoje são os usuários da empresa)
- [ ] 3. Clientes e agendamentos (feitos e testados). Falta horário de funcionamento, folgas e cancelamento pelo app
- [ ] Antes de publicar o app: verificação de telefone (SMS ou WhatsApp), recuperação de senha, união de cadastros duplicados e eliminação de dados a pedido do titular (LGPD)
- [ ] 4. Pedidos de serviço (feito e testado)
- [ ] 5. Nota fiscal
- [ ] Depois: front-ends (CRMs e aplicativos), planos e cobrança

## Como quero que seja feito

A stack escolhida é: Minimal API, Carter, Scalar, Serilog, mapeamento manual, validação manual, handlers em classes, middlewares, autenticação e autorização com JWT, rate limit, retry, versionamento de API e Docker. Toda funcionalidade nova deve usar essas peças.

### Novo caso de uso, nesta ordem
1. **Domain:** entidade herda `Entidade` e declara a chave com nome próprio; regra como método da entidade; falhas esperadas como `Erro` em `<Entidade>Erros`.
2. **Application:** dado do negócio vai no banco da empresa (`IEmpresaContext`); só cadastro e login ficam no central. Pasta `<Funcionalidade>/<CasoDeUso>/` com command ou query, handler e response. Registrar o handler em `AddApplication()`.
3. **Infrastructure:** campo ou tabela nova entra no `DbContext` correspondente, com índices, e gera uma migração.
4. **API:** request, mapeamento `ParaCommand()`, validador (registrar no `Program.cs`) e rota no módulo Carter.
5. **Segurança:** escolher a política por perfil. Em rota de empresa, usar o `empresaId` do token e `EmpresaAtivaFilter`, para uma empresa nunca alcançar dados de outra.
6. **Testes:** regra no Domain e caminho HTTP, incluindo 400, 401, 403 e isolamento entre duas empresas.

### Preferências
- Acesso a recurso que pertence a outra pessoa responde 404, para não revelar que ele existe.
- Listagens são paginadas, para a resposta não crescer sem limite.
- Retry só em leituras, porque repetir uma escrita pode duplicar dados.
- Mudança que quebra o contrato da API vai em uma nova versão (`v2`), sem alterar a `v1`.

## O que evitar
- **MediatR:** handlers em classes bastam e são mais fáceis de acompanhar.
- **Repository:** o handler chama o context diretamente.
- **AutoMapper e similares:** o mapeamento é manual, para ficar explícito.
- **FluentValidation e DataAnnotations em requests:** a validação é manual. DataAnnotations continuam valendo para classes de configuração (`Options`).
- **Devolver entidade na API:** expõe campos internos, como `SenhaHash`.
- **`Remove`, `ExecuteDelete` e `ExecuteUpdate` em entidades:** pulam a exclusão lógica e a auditoria.
- **Atributos de mapeamento ou setters públicos no Domain.**

## Já decidido
- Clean Architecture em 4 projetos, com vertical slice e DDD.
- PostgreSQL com EF Core (substituiu o MongoDB antes de haver dados reais). Os 98 testes passaram depois da troca.
- `IPlataformaContext` e `IEmpresaContext` ficam na Application, que por isso referencia `Microsoft.EntityFrameworkCore`. É uma concessão aceita por não usar repository.
- Login próprio com JWT; sem cadastro público. O Admin da plataforma cria a empresa e o dono; o dono cria os profissionais.
- Um banco por empresa, mais um banco central. O banco da empresa é `vezz_` + nome fantasia simplificado + 6 caracteres, gravado em `Empresa.NomeBanco` e imutável. CPF e CNPJ não entram no nome.
- O nome do produto é Vezz (registro de marca e domínio ainda não verificados).
- Toda tabela tem auditoria e exclusão lógica; nomes no banco em snake_case.
- Índices únicos incluem os excluídos: um e-mail ou documento excluído continua reservado.
- Pessoa física (CPF) ou jurídica (CNPJ) pode contratar; cada tipo tem o próprio bloco de dados em `Empresa`.
- Documento e dados pessoais do contratante: só o Admin da plataforma e o Dono veem.
- Endereço é da empresa (obrigatório no cadastro), não do cliente. Latitude e longitude são opcionais, enviadas por quem cadastra, e gravadas em colunas próprias, para o GPS do app (PostGIS fica para a busca por proximidade).
- Ainda sem busca de salões próximos, conversão de endereço em coordenadas ou edição do endereço.
- Cliente do salão entra com telefone e senha, com uma conta única no Vezz; cada salão tem o próprio cadastro dele.
- Enquanto o telefone não for verificado, nunca ligar uma conta a um cadastro de balcão pelo telefone.
- Pedido do cliente vira agendamento só quando o salão aceita.
- Preço e duração ficam no serviço, sem valor por profissional por enquanto.
- Cliente excluído que volta a se vincular recomeça sem alergias, consentimento e observações.
- Cliente com agendamento futuro não pode ser excluído; o salão cancela antes.
- Agendamento até um ano à frente; `inicio` do agendamento direto exige fuso.
- O dono desativa e reativa profissionais; os agendamentos deles continuam marcados.
- Trocar o telefone da conta exige a senha atual.
- `Proxy:RedesConfiaveis` só é preenchido quando houver proxy reverso.
- Pendências do code review: casos de pedido (limite de pendentes, pedidos de cliente excluído, data e fuso na solicitação).
- Configurações por empresa: sinal (percentual ou valor fixo), horário de funcionamento, antecedência mínima e máxima, cancelamento e falta, encaixe e limite de pendentes para aviso. Grupo omitido no `PUT` mantém o valor.
- Horário e antecedência valem só para pedidos do app; o salão agenda e aceita quando quiser.
- Encaixe é lista de espera (nunca dois no mesmo horário). O limite de pendentes é o total da empresa e só avisa.
- Ainda só gravados: encaixe, sinal, cancelamento. Faltam também envio do aviso e consulta das regras pelo app.
- CI no GitHub Actions: `develop` e `main` só recebem PR; release a cada merge na `develop` (fluxo no `README.md`). O repositório é público.
- Fora do escopo por enquanto: refresh token, eventos de domínio, outbox, deploy automático e HTTPS no container.
