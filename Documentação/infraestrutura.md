# Infraestrutura e CI/CD

Este documento descreve como funciona a integração contínua (CI) e a entrega contínua (CD) do sistema de reservas de salas em um servidor local Ubuntu com Docker, simulando os ambientes de desenvolvimento, homologação e produção.

> **Nota para avaliação local:** o arquivo `docker-compose.yml` na raiz do repositório permanece inalterado para rodar o projeto localmente em qualquer máquina com `docker compose up --build` na porta `3000`. As configurações específicas do servidor local não são versionadas no Git por segurança e portabilidade.

---

## 1. Visão geral

O fluxo separa **validação de código** (executada na nuvem do GitHub) de **build de imagens e implantação** (executados por um *runner* próprio dentro do servidor da rede local):

- **Integração Contínua (CI):** todo *pull request* e todo *push* nas branches `develop`, `homolog` e `main` executam testes automatizados do backend (com PostgreSQL real) e build do frontend nos servidores do GitHub.
- **Deploy contínuo em `dev` e `homolog`:** *pushes* nas branches `develop` e `homolog` disparam o deploy automático no servidor local, construindo as imagens Docker com a etiqueta do commit (`sha7`).
- **Promoção controlada para produção:** a ida para produção acontece **somente por execução manual** do workflow no GitHub, informando o commit (`sha7`) já validado em homologação. A imagem não é recompilada: ela é apenas re-etiquetada para uma versão `vX.Y.Z` e implantada após backup automático do banco.

```mermaid
flowchart LR
    PR["Pull Request / Push (develop, homolog, main)"] --> CI["ci.yml (ubuntu-latest): dotnet test + Postgres e npm run build"]
    DEV_PUSH["Push em develop"] --> RUNNER_DEV["deploy.yml (self-hosted): build sha7 e deploy em dev (:8081)"]
    HML_PUSH["Push em homolog"] --> RUNNER_HML["deploy.yml (self-hosted): build sha7 e deploy em homolog (:8082)"]
    MANUAL["Execucao manual (workflow_dispatch): ambiente=prod, etiqueta=vX.Y.Z, origem=sha7"] --> PROMOTE["Re-etiqueta imagem da homologacao (sem recompilar)"]
    PROMOTE --> BACKUP["Backup automatico do Postgres de prod"]
    BACKUP --> PROD["Deploy em prod (:8083) e checagem /health"]
    ROLLBACK["Execucao manual sem origem (ou falha no /health)"] --> REVERT["Reimplanta etiqueta local anterior"]
```

---

## 2. Ambientes e decisões de arquitetura

Os três ambientes rodam no **mesmo servidor Ubuntu Server com Docker Engine e Docker Compose v2**, acessíveis exclusivamente na rede local (`192.168.0.x`, sub-rede `192.168.0.0/24`), via HTTP:

| Ambiente | Branch / Origem | Projeto Compose | Banco PostgreSQL | Porta na LAN | Gatilho de deploy |
|---|---|---|---|---|---|
| **Desenvolvimento (`dev`)** | `develop` | `uam-dev` | `uam_reservas` | `8081` | Automático a cada *push* em `develop` |
| **Homologação (`homolog`)** | `homolog` | `uam-homolog` | `uam_reservas` | `8082` | Automático a cada *push* em `homolog` |
| **Produção (`prod` / `production`)** | Promoção da homologação (`vX.Y.Z`) | `uam-prod` | `uam_reservas` | `8083` | Somente execução manual (`workflow_dispatch`) |

Cada ambiente possui sua própria rede Docker isolada, containers próprios (`db`, `backend`, `frontend`), volume persistente para o banco de dados e arquivo `.env` separado. Apenas o container `frontend` publica porta no servidor (`8081`, `8082` ou `8083`); o `backend` e o `db` ficam acessíveis apenas dentro da rede interna de cada projeto Compose. Como o frontend é compilado com `BACKEND_URL=http://backend:8080` e cada projeto resolve o nome `backend` para a sua própria rede, **a mesma imagem de container serve para os três ambientes**.

### Por que sem Kubernetes?

Kubernetes adicionaria uma camada pesada de operação (plano de controle, manifestos, *ingress*, gerenciamento de cluster) para um único servidor físico com três instâncias simples de aplicação web e banco de dados. Docker Compose atende ao isolamento entre ambientes com baixa complexidade e consumo reduzido de recursos.

### Por que sem registro de imagens (GHCR, Docker Hub etc.)?

As imagens `uam-api:<etiqueta>` e `uam-web:<etiqueta>` são construídas diretamente no servidor e armazenadas apenas no cache local do Docker (`pull_policy: never` no Compose do servidor). Essa escolha evita:

- dependência de cotas de armazenamento e tráfego de registros gratuitos em repositórios privados;
- envio e download repetido de imagens pela internet a cada deploy na LAN;
- risco de divergência entre o artefato testado em homologação e o implantado em produção, já que a promoção apenas reutiliza a imagem local existente.

---

## 3. Integração Contínua — CI (`ci.yml`)

O workflow [`.github/workflows/ci.yml`](../.github/workflows/ci.yml) é executado nos *runners* gerenciados do GitHub (`ubuntu-latest`) — nunca no servidor local — garantindo que código ainda não revisado de *pull requests* rode em ambiente descartável e isolado.

- **Gatilhos:** `pull_request` e `push` nas branches `develop`, `homolog` e `main`.
- **Concorrência:** cancela execuções anteriores da mesma branch/PR quando um novo commit é enviado (`cancel-in-progress: true`).
- **Permissões:** somente leitura do código (`contents: read`).

São executados dois *jobs* em paralelo:

1. **`backend`:**
   - Sobe um container de serviço `postgres:17` com *healthcheck* (`pg_isready`) para garantir que o banco esteja pronto antes dos testes;
   - Configura o .NET SDK `10.0.x` e define `UAM_TEST_DB` apontando para o PostgreSQL do serviço;
   - Executa `dotnet test backend/Uam.slnx` (testes unitários, de arquitetura e de integração).
2. **`frontend`:**
   - Configura Node.js LTS com cache de dependências do `npm`;
   - Executa `npm ci` e `npm run build` na pasta `frontend` para validar compilação e tipagem.

---

## 4. Entrega Contínua e Promoção — Deploy (`deploy.yml`)

O workflow [`.github/workflows/deploy.yml`](../.github/workflows/deploy.yml) é executado no **runner self-hosted** instalado no servidor Ubuntu (`runs-on: [self-hosted, uam-server]`). O *runner* inicia apenas conexões de saída para o GitHub, dispensando exposição do servidor para a internet.

- **Concorrência:** `cancel-in-progress: false` agrupado por ambiente — garante um deploy por vez em cada ambiente e nunca interrompe uma implantação no meio.
- **Validação de entradas:** antes de acionar os scripts do servidor, o workflow recebe os dados via variáveis de ambiente (`env:`) e valida caracteres permitidos (`^[A-Za-z0-9._-]+$`), ambiente válido (`dev`, `homolog` ou `prod`), SHA de 40 caracteres e formato da `origem` (`7` dígitos hexadecimais, aceita somente quando o ambiente é `prod`).

### Fluxos suportados

1. **Deploy automático (`develop` e `homolog`):**
   - Faz o checkout do código no *runner*;
   - Constrói localmente as imagens `uam-api:<sha7>` e `uam-web:<sha7>` usando o diretório de checkout como contexto;
   - Implanta a etiqueta `<sha7>` em `dev` (porta `8081`) ou `homolog` (porta `8082`).

2. **Promoção para produção (somente execução manual):**
   - Produção **não** dispara por *push* nem automaticamente por tags.
   - A implantação é feita em **Actions → Deploy → Run workflow** preenchendo:
     - `ambiente`: `prod`
     - `etiqueta`: versão de entrega (ex.: `v0.1.0`)
     - `origem`: `sha7` do commit que já está validado em homologação
   - O servidor re-etiqueta localmente as imagens `uam-api:<sha7>` e `uam-web:<sha7>` para `:v0.1.0` **sem recompilar** (o processo falha caso a imagem de origem não exista localmente, impedindo promover código que não tenha passado pela homologação).
   - Antes de subir a nova versão em produção, é feito backup automático do banco de dados de `prod`.

3. **Rollback (manual e automático):**
   - **Rollback manual:** executar o workflow manualmente (`workflow_dispatch`) informando o `ambiente` e a `etiqueta` anterior desejada, deixando o campo `origem` **vazio**. Como as imagens recentes permanecem no servidor, a versão anterior volta ao ar sem recompilação.
   - **Rollback automático:** durante qualquer deploy, se os containers não ficarem saudáveis dentro do tempo limite (`90` segundos), o script de deploy reverte automaticamente para a etiqueta anterior registrada e marca a execução como falha no GitHub Actions.
   - **Atenção às migrations:** o backend aplica migrations do Entity Framework na inicialização (`MigrateAsync`) apenas para frente. Caso uma versão nova tenha alterado o banco de forma incompatível com a versão anterior, o rollback de código deve ser acompanhado da restauração do backup pré-deploy.

---

## 5. Rota `/health` e healthchecks

Para que o Docker e o processo de deploy saibam quando a aplicação realmente está apta a atender requisições, a API expõe a rota `GET /health`:

- Em `backend/Uam.Api/Program.cs`, a verificação é registrada com `AddHealthChecks().AddCheck<BancoHealthCheck>("banco")` e mapeada com `.AllowAnonymous()` (sem exigir autenticação JWT).
- Em [`backend/Uam.Api/Data/BancoHealthCheck.cs`](../backend/Uam.Api/Data/BancoHealthCheck.cs), `BancoHealthCheck` executa `db.Database.CanConnectAsync(cancellationToken)`:
  - Retorna estado saudável (HTTP `200`) quando o PostgreSQL aceita conexão;
  - Retorna estado não saudável (HTTP `503`) se a conexão falhar ou lançar exceção, **sem expor detalhes internos ou mensagens de erro**.

No Compose do servidor, a subida segue cadeia de dependências com *healthchecks*:

1. **`db` (PostgreSQL):** verifica prontidão com `pg_isready` a cada `5s` (até `10` tentativas).
2. **`backend` (API .NET):** só inicia após `db` estar `healthy`. Como a imagem final da API não possui `curl` nem `wget`, o *healthcheck* usa `bash` via `/dev/tcp/127.0.0.1/8080` enviando `GET /health` e conferindo status `200` (a cada `5s`, até `12` tentativas, com `20s` de `start_period`).
3. **`frontend` (Next.js):** só inicia após `backend` estar `healthy`; verifica `http://127.0.0.1:3000/` com `wget` (a cada `5s`, até `12` tentativas, com `10s` de `start_period`).

O script de deploy aguarda até `90` segundos para que todos os serviços do ambiente atinjam o estado `healthy` antes de concluir o deploy.

---

## 6. Backups, retenção e limpeza de imagens

### Backups do PostgreSQL

- **Formato e segurança na gravação:** gerados com `pg_dump -Fc` em arquivo temporário e renomeados apenas ao término bem-sucedido, com permissão `chmod 600`. Antes de iniciar, o script verifica se o ponto de montagem do disco secundário (`/mnt/hd`) está ativo, cancelando a execução caso não esteja para evitar gravar no disco principal por engano.
- **Agenda automática (`cron` do usuário `deploy`, sem `sudo`):**
  - **Produção:** diariamente às `02:00`, além de um backup automático antes de cada deploy em `prod`.
  - **Homologação:** semanalmente aos domingos, às `02:30`.
  - **Desenvolvimento:** sob demanda.
- **Retenção:** backups são mantidos por `14` dias em `prod` e `4` dias em `homolog` e `dev`, preservando sempre no mínimo os `3` arquivos mais recentes de cada ambiente independentemente da data.
- **Restauração:** realizada por script administrativo no servidor que exige confirmação digitando o nome do ambiente, interrompe a API, restaura o dump com `pg_restore --clean --if-exists` e sobe novamente os serviços.

### Retenção e limpeza de imagens Docker

- Ao final de cada deploy, um script de limpeza mantém as últimas `3` etiquetas de cada ambiente (`dev`, `homolog` e `prod`), além das imagens que estiverem em uso pelos containers ativos, removendo etiquetas antigas.
- Semanalmente (domingos às `04:00` via `cron`), uma rotina executa limpeza de imagens pendentes (*dangling*) e cache antigo de build com mais de `7` dias (`168h`).
- Antes de construir ou implantar, o servidor verifica se há pelo menos ~`5 GB` livres em disco, interrompendo o deploy com mensagem clara caso o espaço esteja abaixo do limite.

---

## 7. Segurança

- **Usuário dedicado sem `sudo`:** o *runner* do GitHub e os scripts operam sob o usuário `deploy`, que pertence ao grupo `docker` e **não** possui permissão de `sudo`. *(Como o acesso ao daemon do Docker concede controle administrativo sobre containers no host, o runner é usado exclusivamente em repositório privado e a chave SSH não é compartilhada.)*
- **Firewall (UFW) restrito à LAN:** todas as conexões de entrada são bloqueadas por padrão (`default deny incoming`), liberando apenas SSH (porta `22`) e as portas web (`8081` a `8083`) exclusivamente para a sub-rede local (`192.168.0.0/24`).
- **Binding explícito e portas internas:** como o Docker pode contornar regras do UFW ao publicar portas em `0.0.0.0`, o Compose do servidor publica a porta do frontend explicitamente no IP da LAN (`192.168.0.x`). Banco de dados e API não publicam portas para fora da rede interna do Docker.
- **Acesso SSH e sistema:** login apenas por chave pública (autenticação por senha e login direto como `root` desabilitados) e atualizações automáticas de segurança do Ubuntu habilitadas (`unattended-upgrades`).
- **`.env` fora do Git e JWT por ambiente:** os arquivos `.env` existem apenas no servidor com permissão `chmod 600` dentro de diretório `chmod 700`. Por se tratar de uma simulação em rede local, os três ambientes reutilizam o mesmo usuário/banco e credenciais de administrador do compose padrão, mas cada ambiente possui sua própria **chave de assinatura JWT aleatória e exclusiva** (mínimo de 32 caracteres validado na subida da API), garantindo que um token gerado em `dev` ou `homolog` não seja válido em `prod`.
- **Logs e disponibilidade:** os containers usam `restart: unless-stopped` e rotação de logs (`json-file` limitado a `3` arquivos de `10 MB`) para impedir que logs preencham o disco.

---

## 8. O que fica fora do repositório e como reproduzir

### Separação entre repositório e servidor

- **No repositório (GitHub):** código-fonte da aplicação (incluindo a rota `/health`), workflows `.github/workflows/ci.yml` e `.github/workflows/deploy.yml`, e o `docker-compose.yml` da raiz (para execução local).
- **Apenas no servidor (em `/mnt/hd/uam/`, fora do Git de propósito):**
  - `uam.conf`: arquivo único de configuração com caminhos (como pasta raiz e pasta de backups), IP da LAN, portas, limites de disco e regras de retenção;
  - `docker-compose.server.yml`: definição de produção/homolog/dev com variáveis obrigatórias (`${VAR:?}`), `pull_policy: never`, *healthchecks*, bind na LAN e rotação de logs;
  - `bin/`: scripts de build, deploy, promoção, backup, restauração e limpeza;
  - `<amb>/.env`: variáveis de ambiente e chave JWT de cada ambiente;
  - arquivos de estado do deploy (`.tag`, `.previous_tag`, `.history`) e diretório de backups.

Manter esses arquivos fora do Git evita expor segredos ou detalhes específicos da máquina local e preserva a portabilidade do repositório para quem clona e executa o projeto localmente.

### Como reproduzir em alto nível

1. **Preparar o servidor:** instalar Ubuntu Server, Docker Engine e Docker Compose v2; montar o disco de dados e criar o usuário `deploy` no grupo `docker` (sem `sudo`) dono de `/mnt/hd/uam/` (`chmod 700`).
2. **Proteger a rede:** configurar o firewall UFW negando entradas e liberando SSH (`22`) e portas `8081–8083` apenas para a sub-rede local; configurar SSH por chave.
3. **Configurar `/mnt/hd/uam/`:** criar o `uam.conf`, o Compose do servidor (com variáveis obrigatórias, *healthchecks*, `pull_policy: never` e bind no IP da LAN) e os scripts operacionais que atendem ao contrato chamado pelo `deploy.yml` (`build.sh`, `deploy.sh`, `promote.sh`, além de backup, restauração e limpeza).
4. **Gerar os `.env`:** criar um `.env` (`chmod 600`) para `dev`, `homolog` e `prod`, cada um com sua `JWT_KEY` aleatória e exclusiva (em uso fora da simulação local, definindo também usuário e senhas próprios por ambiente).
5. **Conectar o GitHub Actions:** instalar e registrar o *runner* self-hosted no servidor com a *label* `uam-server` rodando como serviço do usuário `deploy`, e criar os *Environments* `dev`, `homolog` e `production` no repositório.
6. **Agendar manutenção:** configurar no `crontab` do usuário `deploy` os horários de backup automático (`prod` e `homolog`) e a limpeza semanal do Docker.

---

## 9. Limitações assumidas

- **Plano gratuito do GitHub em repositório privado:** o plano gratuito do GitHub em repositórios privados não disponibiliza aprovadores obrigatórios de *Environment* (*Required reviewers*) nem proteção de branch (*branch protection*). Como contorno explícito, o deploy em produção é feito somente por execução manual (`workflow_dispatch`) informando o `sha7` de origem da homologação.
- **Credenciais iguais entre os ambientes:** por se tratar de simulação em rede local, `dev`, `homolog` e `prod` compartilham o mesmo usuário e senha de banco, o mesmo banco (`uam_reservas`) e o mesmo administrador do compose padrão, variando apenas a chave `JWT_KEY` (aleatória e distinta por ambiente). Em uso real em produção, as credenciais de banco e administrador seriam distintas e fortes em cada ambiente.
- **Três ambientes no mesmo servidor:** `dev`, `homolog` e `prod` compartilham CPU, memória e disco na mesma máquina física; um pico de uso ou falha do host impacta todos os ambientes.
- **Backups no mesmo servidor/disco:** os dumps do PostgreSQL são salvos localmente sem réplica externa automática; uma falha física do disco atinge banco e backups ao mesmo tempo (mitigável com cópia manual periódica para outra máquina via `scp`).
- **HTTP sem TLS (apenas LAN):** não há certificado HTTPS nem proxy reverso; aceitável apenas porque o acesso é restrito à rede local e o ambiente é acadêmico.
- **Sem dados reais em produção:** o ambiente de produção simula o ciclo de entrega contínua da disciplina e não armazena dados sensíveis reais.
- **Migrations apenas incrementais:** o Entity Framework executa migrations para frente na inicialização; voltar uma versão cujo esquema de banco mudou de forma incompatível requer restaurar o backup pré-deploy manualmente.
