# Vezz

Sistema de pedidos e agendamentos para estabelecimentos em geral. Backend em Minimal API (.NET 10) com PostgreSQL.

Como rodar e testar: veja o [CLAUDE.md](CLAUDE.md). Desenho do sistema: [docs/arquitetura.md](docs/arquitetura.md).

## Ambiente de teste

API no Render e PostgreSQL no Neon, nos planos gratuitos. Use somente dados fictícios.

1. No [Neon](https://neon.com), crie um projeto na região US East (N. Virginia) e copie os dados da conexão direta (host sem `-pooler`) neste formato, sem o nome do banco: `Host=<host>;Username=<usuario>;Password=<senha>;SSL Mode=Require`.
2. No [Render](https://render.com), use **New > Blueprint** com este repositório e preencha a conexão, o e-mail e uma senha nova para o Admin. O [render.yaml](render.yaml) traz o resto.
3. A tela de testes fica em `https://<endereço-do-serviço>/scalar`.

O deploy é automático: cada release publicado na `main` dispara um deploy no Render (`autoDeployTrigger: commit` no `render.yaml`). Se o serviço tiver sido criado à mão, confira em *Settings → Build & Deploy → Auto-Deploy* se está em **On Commit**. A API aplica as migrações ao subir, então o banco do Neon também é atualizado. Após 15 minutos sem uso a API dorme, e a primeira chamada demora cerca de um minuto.

Quem for testar recebe um usuário de demonstração, nunca o Admin.

## Fluxo de trabalho

`develop` e `main` não recebem push direto: tudo entra por PR.

### Funcionalidade
1. Crie a branch a partir da `develop`: `git switch -c feature/minha-mudanca origin/develop`.
2. Faça os commits e `git push -u origin feature/minha-mudanca`.
3. A esteira roda as verificações e, se passarem, abre a PR para a `develop`.
4. Faça o merge.

### Release
Cada merge na `develop` cria a branch `release/vX.Y.Z`, um release em rascunho e a PR para a `main`. Ele substitui o rascunho anterior, se houver. O merge dessa PR publica a versão.

A versão sobe o último número. Para subir o do meio ou o primeiro, coloque o rótulo `versao:minor` ou `versao:major` na PR da feature antes do merge.

### Correção urgente
1. Crie a branch a partir da `main`: `git switch -c hotfix/minha-correcao origin/main`.
2. Faça o push. A esteira abre a PR para a `main`.
3. O merge publica a versão e abre a PR de volta para a `develop`. Faça o merge dela também.

Se essa volta tiver conflito, resolva em uma branch `feature/` criada da `develop`, juntando a `main` nela.

## Verificações
Build e testes, busca de segredos (Gitleaks), pacotes NuGet vulneráveis e build da imagem Docker.
