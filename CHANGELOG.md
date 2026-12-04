# Changelog

Todas as alterações notáveis neste projeto serão documentadas neste arquivo.

O formato é baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

Entrega parcial referente ao módulo de **Usuários e Perfis (RF01–RF05)** na branch `feature/usuarios-perfis`.

> **Escopo e pendências:** Os requisitos **RF26–RF28** (recuperação de senha, exclusão da própria conta e exclusão de usuário pelo administrador), bem como os módulos de salas, reservas, inscrições e notificações, **não foram implementados** nesta entrega. As imagens Docker (`backend/Dockerfile`, `frontend/Dockerfile` e `docker-compose.yml`) foram construídas e validadas localmente com o roteiro de telas (53 casos, 52 conforme o esperado; a exceção é que um usuário inativado só é desconectado ao recarregar a página ou chamar a API).

### Adicionado

#### Backend (`backend/Uam.Api` — ASP.NET Core .NET 10, EF Core + PostgreSQL)
- **Modelo de dados e inicialização**:
  - Entidades `Usuario` (perfis `PENDENTE`, `ADMIN`, `PROFESSOR`, `ALUNO`; status `ATIVO`, `INATIVO`, `EXCLUIDO`) e `SolicitacaoPerfil` (`PENDENTE`, `APROVADA`, `REJEITADA`, com token de concorrência `Versao` mapeado para `xmin`), com índice único de e-mail (`ux_usuario_email`).
  - Migration inicial (`20261204030007_Inicial`) aplicada automaticamente na inicialização da API.
  - `AdminSeeder` idempotente: cria o administrador base configurável (`Admin__Nome`, `Admin__Email`, `Admin__Senha`) apenas quando não existe nenhum administrador ativo e o e-mail está livre, sem sobrescrever contas existentes.
- **RF01 — Cadastro público (`POST /api/auth/registro`)**:
  - Valida nome, e-mail, senha (8 a 128 caracteres) e perfil desejado (`ALUNO` ou `PROFESSOR`, recusando `ADMIN`), normaliza o e-mail, gera hash de senha com `PasswordHasher<Usuario>`, cria a conta como `PENDENTE` com sua solicitação inicial e retorna `409 Conflict` para e-mail já cadastrado.
- **RF02 — Análise de solicitações de perfil (`GET /api/solicitacoes`, `POST /api/solicitacoes/{id}/aprovar`, `POST /api/solicitacoes/{id}/rejeitar`)**:
  - Rotas restritas a `ADMIN` para listar solicitações ordenadas da mais recente para a mais antiga (com filtro opcional por status) e aprovar ou rejeitar solicitações pendentes com justificativa opcional (até 500 caracteres), aceitando corpo vazio e registrando avaliador e data/hora, com controle de concorrência otimista (`409 Conflict` se já analisada).
- **RF03 — Autenticação e sessão (`POST /api/auth/login`, `GET /api/auth/me`)**:
  - Emite JWT (`HS256`) contendo apenas o identificador do usuário (`sub`) e atualiza hashes antigos no login quando necessário.
  - Recusa contas excluídas ou credenciais inválidas com `401 Unauthorized` (mesma mensagem) e contas pendentes, rejeitadas (incluindo a justificativa, se existir) ou inativas com `403 Forbidden`.
  - Valida perfil e status atualizados no banco a cada requisição autenticada (`UsuarioAtualValidator`), tornando imediatos a inativação e o ajuste de perfil em tokens já emitidos.
- **RF04 — Gerenciamento de usuários (`GET /api/usuarios`, `GET /api/usuarios/{id}`, `PUT /api/usuarios/{id}`)**:
  - Rotas restritas a `ADMIN` com busca por nome/e-mail e filtros por `perfil` e `status`.
  - Edição de nome, e-mail, perfil e status (`ATIVO`/`INATIVO`), impedindo que o administrador altere o próprio perfil ou status e impedindo alteração direta de perfil de contas `PENDENTE` fora da aprovação.
  - Serialização das edições via *advisory lock* do PostgreSQL (`pg_advisory_xact_lock`) para evitar que edições simultâneas deixem o sistema sem administrador ativo, além de verificação opcional de concorrência via `atualizadoEm` (`409 Conflict`).
- **RF05 — Controle de acesso e validação**:
  - Autorização por perfil (`ADMIN`, `PROFESSOR`, `ALUNO`) nas rotas da API.
  - Validação contra caractere nulo (`SemCaractereNuloAttribute`) e tradução das mensagens de validação, *model binding* e leitura de JSON para português (`MensagensEmPortugues`, no formato `ProblemDetails`).

#### Frontend (`frontend/` — Next.js App Router + TypeScript)
- **Telas**: início (`/`), cadastro (`/cadastro`), login (`/login`), aprovação de solicitações (`/solicitacoes`) e consulta/edição de usuários (`/usuarios`), com guarda de interface `SomenteAdmin` e layout adaptado para telas estreitas em Solicitações (`.cartoes`).
- **Cliente de API e sessão (`lib/api.ts`, `components/Sessao.tsx`)**:
  - Proxy de `/api/:path*` para `BACKEND_URL` via `next.config.ts` (`output: "standalone"`).
  - Armazenamento de token em `localStorage`, encerramento de sessão apenas em respostas `401` fora do login (com aviso na tela de login), preservação do token com aviso de indisponibilidade quando a API não responde, descarte de respostas fora de ordem em listagens e tratamento de conflito `409` e limpeza de erros no formulário de edição de usuários.

#### Testes (`backend/Uam.Tests` — xUnit)
- Testes unitários (`TokenServiceTests`, `UsuarioTests`) e de integração com `WebApplicationFactory<Program>` em bancos PostgreSQL temporários (`AdminSeedTests`, `AutenticacaoTests`, `AutorizacaoTests`, `MensagensValidacaoTests`, `RegistroTests`, `SolicitacoesTests`, `UsuariosTests`).

#### Infraestrutura, configuração e documentação
- `docker-compose.db.yml` (PostgreSQL 17 Alpine para desenvolvimento e testes locais) e `docker-compose.yml` (serviços `db`, `backend` e `frontend`).
- `backend/Dockerfile`, `backend/.dockerignore`, `frontend/Dockerfile` (com `ARG BACKEND_URL`), `frontend/.dockerignore`, `backend/dotnet-tools.json` e `.gitignore`.

### Alterado
- `README.md`: adicionadas instruções para execução com Docker Compose e desenvolvimento local, credenciais padrão de desenvolvimento do administrador base, tabela de variáveis de ambiente, rotas da API implementadas (RF01–RF05) e comandos de verificação e migrations.
