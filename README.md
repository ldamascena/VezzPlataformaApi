# Vezz

Sistema de pedidos e agendamentos para estabelecimentos em geral. Backend em Minimal API (.NET 10) com PostgreSQL.

Como rodar e testar: veja o [CLAUDE.md](CLAUDE.md). Desenho do sistema: [docs/arquitetura.md](docs/arquitetura.md).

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
