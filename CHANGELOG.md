# Changelog

Todas as alterações notáveis neste projeto serão documentadas neste arquivo.

O formato é baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

Entrega referente ao módulo de **Salas (RF06–RF09, RF32)**, correções e **novo UI/UX** na branch `feature/salas`, somada à entrega anterior de **Usuários e Perfis (RF01–RF05)** da branch `feature/usuarios-perfis`.

> **Escopo e pendências (`feature/salas`):** Os tipos de sala utilizam uma lista fixa pré-cadastrada (sem CRUD de tipos) e o requisito **RF10** (consulta de disponibilidade de sala para reservas) **não foi implementado** nesta entrega (ficando para o módulo de reservas, junto com RF11–RF18 e RF34), assim como inscrições, notificações e **RF26–RF28**. A imagem Docker desta entrega foi construída e testada com o roteiro de telas: regressão com 52 de 53 casos conforme o esperado (exceção conhecida do usuário inativado), salas com os três perfis, sem bloqueadores. Os dois ajustes cosméticos encontrados (acento em "Localização" na validação e colunas Nome e E-mail espremidas em Solicitações) foram corrigidos depois dessa rodada. A validação local foi feita com `dotnet test` (167/167 testes passando em 3 execuções após as correções, com PostgreSQL local; migration `Salas` aplicada, revertida e reaplicada em banco descartável) e com o roteiro de telas em ambiente de desenvolvimento (53 casos de regressão, 52 conforme o esperado — mantendo a exceção conhecida de usuário inativado — além dos cenários de salas e responsividade em 390px, antes das últimas correções de UI/UX).

> **Histórico anterior (`feature/usuarios-perfis`):** Os requisitos **RF26–RF28** (recuperação de senha, exclusão da própria conta e exclusão de usuário pelo administrador), bem como os módulos de salas, reservas, inscrições e notificações, **não foram implementados** naquela entrega. As imagens Docker (`backend/Dockerfile`, `frontend/Dockerfile` e `docker-compose.yml`) daquela etapa foram construídas e validadas localmente com o roteiro de telas (53 casos, 52 conforme o esperado; a exceção é que um usuário inativado só é desconectado ao recarregar a página ou chamar a API).

### Adicionado

#### Backend — Salas (`backend/Uam.Api` — `feature/salas`)
- **Modelo de dados e migration (`Salas`)**:
  - Entidades `TipoSala` (tabela `tipo_sala`, índice único `ux_tipo_sala_nome` e carga fixa inicial: `Laboratório`, `Auditório` e `Sala de aula`, sem CRUD de tipos) e `Sala` (tabela `sala`, restrição `ck_sala_capacidade` exigindo `capacidade > 0`, chave estrangeira restritiva para `tipo_sala` e token de concorrência em `AtualizadoEm`).
  - Migration `20261204134855_Salas` com criação de `tipo_sala` e `sala`, seed dos três tipos fixos e índice único case-insensitive `ux_sala_nome` sobre `lower(nome)` (inclusive mantendo reservados nomes de salas desativadas).
- **RF06 e RF07 — Cadastro e alteração de salas (`POST /api/salas`, `PUT /api/salas/{id}`)**:
  - Rotas restritas a `ADMIN` com validação de `Nome` (até 100 caracteres, sem caractere nulo, com `Trim`), `TipoSalaId` válido (`400 Bad Request` caso contrário), `Capacidade` (`1` a `100.000`) e `Localizacao` (até 150 caracteres, sem caractere nulo, com `Trim`).
  - Unicidade case-insensitive de nome tratada via verificação prévia e captura de violação de `ux_sala_nome` (`DbErrors.IsNomeSalaDuplicado`), retornando `409 Conflict`.
  - `PUT /api/salas/{id}` não altera a situação (`ativa`) da sala e suporta controle de concorrência otimista via `atualizadoEm` (`409 Conflict`).
- **RF08 — Desativação e reativação de salas (`POST /api/salas/{id}/desativar`, `POST /api/salas/{id}/reativar`)**:
  - Rotas restritas a `ADMIN`, sem exclusão física, executando `UPDATE` condicional idempotente que atualiza `ativa` e `atualizado_em` apenas quando a situação muda (invalidando edições abertas sobre a versão anterior) e retorna `404 Not Found` para sala inexistente.
- **RF09 e RF32 — Consulta e busca de salas e tipos (`GET /api/salas`, `GET /api/salas/{id}`, `GET /api/tipos-sala`)**:
  - Rotas autenticadas para qualquer perfil (`ADMIN`, `PROFESSOR`, `ALUNO`); usuários não administradores visualizam somente salas ativas (o filtro `ativa` é ignorado e `GET /api/salas/{id}` retorna `404` para salas inativas).
  - Filtros combináveis por `nome` (trecho sem diferenciar maiúsculas/minúsculas, tratando curingas como texto literal), `tipoSalaId`, `capacidadeMinima` e `ativa` (para `ADMIN`), com ordenação por nome e identificador.

#### Frontend — Salas e base visual (`frontend/` — `feature/salas`)
- **Base visual e componentes compartilhados (`app/globals.css`, `components/Estados.tsx`, `components/Sessao.tsx`)**:
  - Paleta com contraste AA, escala de tipografia e espaçamentos, variáveis CSS, indicadores de foco (`:focus-visible`), link de acessibilidade `Pular para o conteúdo`, cabeçalho e navegação semântica com `aria-current="page"`, painéis, cartões de atalho (`.atalhos`), variantes de botões (primário, `.secundario`, `.perigo`), estados de formulário e tabelas responsivas em cartões via container queries (`.cartoes` e `.larga`).
  - Componentes `Carregando` (`role="status"`) e `Selo` para exibição de situação/status com rótulo textual.
  - Guarda `RequerLogin` e item `Salas` no menu de navegação para todos os usuários autenticados, além dos tipos `TipoSala` e `Sala` em `lib/api.ts`.
- **Tela de salas (`/salas` — `app/salas/page.tsx`)**:
  - Consulta para qualquer usuário logado com busca por nome, tipo, capacidade mínima e situação (apenas `ADMIN`), estados de carregamento, lista vazia e erro com botão `Tentar novamente`.
  - Cadastro, edição (com tratamento de conflito `409` sem sobrescrever formulário aberto de outra sala) e ações de desativar/reativar restritos a `ADMIN`, com descarte de respostas fora de ordem e layout em cartões para telas menores.

#### Testes — Salas (`backend/Uam.Tests` — `feature/salas`)
- Testes de integração em `SalasTests` e `SalasCoberturaTests` cobrindo lista fixa de tipos, autorização por rota (`401`/`403`), visibilidade de ativas/inativas para `ALUNO` e `PROFESSOR`, `404`, limites e `Trim`, validações `400` sem persistência e mensagens em português, unicidade case-insensitive (inclusive em sala desativada e com acentos), concorrência em cadastros, edições e desativar/reativar, filtros (incluindo curingas `%`/`_`) e restrições do banco (`ck_sala_capacidade`, `ux_sala_nome` e chave estrangeira de `tipo_sala`).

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
- `docker-compose.yml` (serviços `db`, `backend` e `frontend`).
- `backend/Dockerfile`, `backend/.dockerignore`, `frontend/Dockerfile` (com `ARG BACKEND_URL`), `frontend/.dockerignore`, `backend/dotnet-tools.json` e `.gitignore`.

### Alterado
- **UI/UX das telas existentes (`frontend/`)**:
  - Início (`app/page.tsx`): título padronizado e cartões de atalho para `Salas`, `Solicitações` e `Usuários` conforme o perfil do usuário.
  - Login e Cadastro (`app/login/page.tsx`, `app/cadastro/page.tsx`): formulários em painel estreito (`.painel.estreito`), destaque de aviso de sessão encerrada (`.aviso`) e textos de carregamento nos botões (`Entrando…`, `Enviando…`).
  - Solicitações e Usuários (`app/solicitacoes/page.tsx`, `app/usuarios/page.tsx`): filtros rotulados em painel, estados padronizados (`Carregando`, `Selo`, `.vazio`), tabelas responsivas em cartões com `data-rotulo`, botão de rejeição com estilo `.perigo`, `aria-label` nas ações de edição e foco automático no campo de nome ao editar usuário.
- **Validação em português (`backend/Uam.Api/Validacao/MensagensEmPortugues.cs`)**: incluída tradução padrão para `RangeAttribute` (`"O campo {0} deve estar entre {1} e {2}."`).
- **`README.md`**: adicionadas as rotas de tipos de sala e salas (`RF06–RF09`, `RF32`) e atualizada a nota de concorrência (`atualizadoEm`) para incluir `PUT /api/salas/{id}`, além das instruções iniciais de Docker Compose, desenvolvimento local, credenciais padrão de desenvolvimento do administrador base, tabela de variáveis de ambiente, rotas `RF01–RF05` e comandos de verificação e migrations.

### Corrigido
- **Formulários (`app/salas`, `app/usuarios`)**: cadastro e edição passam a ocupar a largura do conteúdo, em duas colunas no desktop e uma no celular.
- **Edição de usuários**: concluir ou falhar um salvamento não fecha nem substitui o formulário aberto de outro usuário, e o foco volta ao botão de origem.
- **Concorrência em edição de salas (`SalasController.cs`, `AppDbContext.cs`)**: configurado `Sala.AtualizadoEm` como token de concorrência no EF Core (`IsConcurrencyToken`) e comparação em microssegundos no `PUT /api/salas/{id}`, evitando que edições simultâneas da mesma versão se sobrescrevam silenciosamente (achado `S-A1`).
- **Responsividade e quebra de texto em tabelas (`frontend/app/globals.css`, `app/solicitacoes/page.tsx`)**: aplicada a classe `.larga` com breakpoint de contêiner em `62rem` para evitar ocultação de ações em larguras intermediárias em Solicitações e Salas, e adicionada a classe `.livre` (`overflow-wrap: anywhere`) para impedir que textos longos sem espaços empurrem os botões para fora da área visível (achado `S-A2`).
- **Acessibilidade e usabilidade na tela de salas (`frontend/app/salas/page.tsx`)**:
  - Devolução de foco para o botão de origem (ou para o título da página caso o item saia do filtro) após salvar, cancelar ou desativar/reativar (achado `S-A3`).
  - Evitada a duplicação `"Sala Sala ..."` nas mensagens quando o nome da sala já inicia com `"Sala"` (achado `S-A4`).
  - Limpeza da mensagem de sucesso/erro anterior ao alterar os filtros de busca (achado `S-A5`).
  - Exibição de aviso acessível e estado inválido no filtro de capacidade mínima quando o valor digitado não é inteiro positivo válido (até 9 dígitos), com recriação do campo ao clicar em `Limpar filtros` (achado `S-A6`).
  - Tratamento de falha ao carregar `/api/tipos-sala` com opção `Tentar novamente` e proteção para não fechar ou substituir um formulário recém-aberto de outra sala ao concluir ou falhar requisição anterior.
