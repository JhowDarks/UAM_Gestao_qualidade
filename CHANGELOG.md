# Changelog

Todas as alterações notáveis neste projeto serão documentadas neste arquivo.

O formato é baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

Entrega referente ao módulo de **Conta do usuário (RF26–RF28)** na branch `feature/conta`, somada às entregas anteriores de **Notificações (RF29–RF31)** (`feature/notificacoes`), **Inscrições e filtros (RF19–RF25, RF33)** (`feature/inscricoes`), **refatoração em camadas MVC (`refactor/arquitetura-mvc`)**, **infraestrutura de CI/CD e `/health` (`feature/infra`)**, **Reservas (RF10–RF18, RF34)** (`feature/reservas`), **Salas (RF06–RF09, RF32)** (`feature/salas`) e **Usuários e Perfis (RF01–RF05)** (`feature/usuarios-perfis`). Com esta entrega, **todos os requisitos funcionais do projeto (`RF01–RF34`) estão implementados**.

> **Escopo e limitações (`feature/conta`):** A recuperação de senha (**RF26**) é atendida pelo administrador (sem envio de e-mail nem token por e-mail), que informa a nova senha ao usuário por fora do sistema após confirmar sua identidade. A exclusão de conta (**RF27–RF28**) é puramente lógica pela flag (`status = EXCLUIDO` e `excluidoEm`), sem anonimização nem remoção de dados ou notificações, mantendo o e-mail ocupado e o histórico preservado. Limitações conhecidas: sessões já abertas (tokens JWT válidos) continuam funcionando após o administrador redefinir a senha até o token expirar, e a rota anônima `POST /api/auth/recuperar-senha` não possui limite de taxa (*rate limit*).

> **Histórico anterior (`feature/notificacoes`):** As notificações funcionam exclusivamente dentro do sistema (sem e-mail, push ou mensageria externa). Os requisitos **RF26–RF28** (recuperação de senha e exclusão de conta/usuário) continuavam fora do escopo daquela entrega.

> **Histórico anterior (`feature/inscricoes`):** Os módulos de **notificações (RF29–RF31)** e **RF26–RF28** (recuperação de senha e exclusão de conta/usuário) continuam fora do escopo desta entrega; os cancelamentos de inscrição permanecem registrados com status e data/hora (`CANCELADA` e `canceladaEm`) para uso futuro nas notificações.

> **Histórico anterior (`feature/reservas`):** Os módulos de **notificações (RF29–RF31)** e **inscrições (RF19–RF25, RF33)** não faziam parte daquela entrega, assim como **RF26–RF28**; os tipos de atividade usam lista fixa (`Aula`, `Workshop`, `Monitoria`, sem CRUD). Decisões aplicadas: redução de capacidade da sala abaixo de reserva futura confirmada retorna `409`; inativar ou mudar o perfil de professor cancela suas reservas futuras na mesma transação mediante confirmação; antecedência mínima de 6 horas no mesmo dia (fuso `America/Sao_Paulo`) vale só na criação; reserva em andamento em sala desativada não pode ser alterada (`409`), apenas cancelada. Validação: `dotnet test` com **237/237** testes passando após as correções finais de backend (antes **235/235** em 3 execuções) e roteiro de telas em ambiente local com API e frontend reais (regressão 52/53 OK com exceção conhecida X01, amostra de salas, fluxos de reservas, perfis, confirmações, 390px e simulação de erro de rede). A imagem Docker desta entrega foi construída e testada com o roteiro de telas: regressão com 52 de 53 casos conforme o esperado (exceção conhecida `X01`), reservas, conflitos sob concorrência, fuso `America/Sao_Paulo`, cancelamentos por desativação de sala e de professor e as correções finais (`P2-1`, `P2-2`, `R-A1`, `R-A3` e `P3-2`) confirmadas com o back end real. Não foram testados o botão "Tentar novamente" após religar o back end, o deadlock da troca cruzada de salas em concorrência real, outros navegadores, celular real e leitor de tela. Os campos de data e hora seguem a localidade do navegador. O aviso das 6 horas, que aparecia duplicado ao enviar uma nova reserva, foi corrigido depois dessa rodada.

> **Histórico anterior (`feature/salas`):** Os tipos de sala utilizam uma lista fixa pré-cadastrada (sem CRUD de tipos) e o requisito **RF10** (consulta de disponibilidade de sala para reservas) **não foi implementado** nesta entrega (ficando para o módulo de reservas, junto com RF11–RF18 e RF34), assim como inscrições, notificações e **RF26–RF28**. A imagem Docker desta entrega foi construída e testada com o roteiro de telas: regressão com 52 de 53 casos conforme o esperado (exceção conhecida do usuário inativado), salas com os três perfis, sem bloqueadores. Os dois ajustes cosméticos encontrados (acento em "Localização" na validação e colunas Nome e E-mail espremidas em Solicitações) foram corrigidos depois dessa rodada. A validação local foi feita com `dotnet test` (167/167 testes passando em 3 execuções após as correções, com PostgreSQL local; migration `Salas` aplicada, revertida e reaplicada em banco descartável) e com o roteiro de telas em ambiente de desenvolvimento (53 casos de regressão, 52 conforme o esperado — mantendo a exceção conhecida de usuário inativado — além dos cenários de salas e responsividade em 390px, antes das últimas correções de UI/UX).

> **Histórico anterior (`feature/usuarios-perfis`):** Os requisitos **RF26–RF28** (recuperação de senha, exclusão da própria conta e exclusão de usuário pelo administrador), bem como os módulos de salas, reservas, inscrições e notificações, **não foram implementados** naquela entrega. As imagens Docker (`backend/Dockerfile`, `frontend/Dockerfile` e `docker-compose.yml`) daquela etapa foram construídas e validadas localmente com o roteiro de telas (53 casos, 52 conforme o esperado; a exceção é que um usuário inativado só é desconectado ao recarregar a página ou chamar a API).

### Adicionado

#### Backend — Conta do usuário (`backend/Uam.Api` — `feature/conta`)
- **Modelo de dados e migration `Conta` (`20261207053849_Conta`)**:
  - Entidade `PedidoRecuperacaoSenha` (`Domain/PedidoRecuperacaoSenha.cs`, tabela `pedido_recuperacao_senha` em `AppDbContext`, chaves estrangeiras restritivas para `usuario_id` e `atendido_por_id`) com índice único parcial `ux_pedido_senha_pendente` (`atendido_em IS NULL`) permitindo no máximo um pedido pendente por usuário e preservando histórico dos atendidos.
  - Novo valor `PedidoSenhaDuplicado` em `FalhaGravacao` e detector `DbErrors.IsPedidoSenhaDuplicado` para tratar pedidos simultâneos na gravação.
- **RF26 — Recuperação de senha via administrador (`Contracts/Conta.cs`, `AuthController`, `AuthService`, `UsuariosController`, `UsuarioService`, `IPedidoSenhaRepository`, `PedidoSenhaRepository`)**:
  - `POST /api/auth/recuperar-senha` (público): valida apenas formato do e-mail (`400` em `errors.Email`) e responde sempre `202 Accepted` com a mesma mensagem fixa (`MensagemResponse`), sem revelar se o e-mail existe ou o estado da conta; cria pedido pendente apenas para conta ativa com perfil de acesso, sem duplicar pedidos pendentes.
  - `GET /api/usuarios/pedidos-senha` (`ADMIN`): lista pedidos não atendidos de contas não excluídas, ordenados dos mais antigos para os mais recentes (`PedidoSenhaResponse`).
  - `PUT /api/usuarios/{id}/senha` (`ADMIN`): valida `novaSenha` (`DefinirSenhaRequest`, 8 a 128 caracteres, mesmas regras do cadastro), grava o novo hash, marca os pedidos pendentes do usuário como atendidos (`atendido_em`, `atendido_por_id`) sem alterar `atualizadoEm` e recusa contas `EXCLUIDO` (`409`) ou autor que deixou de ser administrador ativo (`403`).
- **RF27 e RF28 — Exclusão lógica da própria conta e de usuários pelo administrador (`ContaController`, `UsuariosController`, `UsuarioService`)**:
  - `GET /api/conta/exclusao` (`ALUNO`, `PROFESSOR`) e `GET /api/usuarios/{id}/exclusao` (`ADMIN`): pré-visualização das contagens da exclusão (`ExclusaoResponse`: `reservasCanceladas`, `inscritosAvisados`, `inscricoesCanceladas`).
  - `POST /api/conta/excluir` (autenticado; `ALUNO` e `PROFESSOR`, recusando `ADMIN` com `403`): exige `senha` atual (`400` `"Senha atual incorreta."` sem excluir nem derrubar sessão), marca `Status = EXCLUIDO` e `ExcluidoEm`, e executa a mesma cascata da inativação na mesma transação.
  - `DELETE /api/usuarios/{id}` (`ADMIN`): exclui contas `ATIVO`, `INATIVO` ou `PENDENTE` sem exigir senha do alvo, retornando `ExclusaoResponse`; impede autoexclusão (`409`), protegendo o último administrador ativo inclusive em chamadas concorrentes entre administradores (`TravarEdicaoAsync`), e retorna `409` se a conta já estiver excluída.

#### Frontend — Recuperação de senha e exclusão de conta (`frontend/` — `feature/conta`)
- **Recuperação de senha (`/recuperar-senha` — `app/recuperar-senha/page.tsx`, `app/login/page.tsx`)**:
  - Tela pública `/recuperar-senha` linkada em `/login` (`Esqueci minha senha`), enviando `POST /api/auth/recuperar-senha` e exibindo a resposta padrão em região `role="status"`.
- **Minha conta (`/conta` — `app/conta/page.tsx`, `components/Sessao.tsx`, `components/Exclusao.tsx`)**:
  - Nova página `/conta` e item `Minha conta` no menu para `ALUNO` e `PROFESSOR`, com diálogo de confirmação para exclusão da própria conta exibindo o resumo de impactos (`ResumoExclusao` via `useContagemExclusao`), exigindo a senha atual e redirecionando para `/login` via `contaExcluida()` com aviso de conta excluída.
- **Gestão de senhas e exclusão na tela de usuários (`app/usuarios/page.tsx`, `components/Senhas.tsx`, `components/Confirmacao.tsx`, `lib/api.ts`, `app/globals.css`)**:
  - Seção `Pedidos de senha` com contador e listagem dos pedidos pendentes (`PedidosSenha`), diálogo `DefinirSenha` (com confirmação de senha, regra de 8 a 128 caracteres e instrução de repassar por fora do sistema) acessível pelos pedidos e pela edição de usuário, e ação `Excluir usuário` (oculta para o próprio administrador) com diálogo de confirmação exibindo prévia das contagens e aviso de irreversibilidade.
  - Evolução de `Confirmacao.tsx` com suporte a `formulario`, `bloqueado`, `ocupado` e gerenciamento de foco em caso de `erro`.

#### Testes — Conta do usuário (`backend/Uam.Tests` — `feature/conta`)
- `ContaTests`: `13` testes de integração cobrindo resposta uniforme e não duplicação do pedido anônimo de senha, listagem e definição de nova senha pelo administrador, autorização por perfil, validação de senha atual na exclusão própria e bloqueio para `ADMIN`, exclusão lógica apenas pela flag com cascata de reservas/inscrições e notificações, bloqueio de edição/aprovação/redefinição/reexclusão para contas excluídas, exclusão de contas `PENDENTE` e `INATIVO`, proteção contra autoexclusão e exclusão simultânea de administradores, e concorrência com cancelamentos, inscrições e trava de edição.

#### Backend — Notificações (`backend/Uam.Api` — `feature/notificacoes`)
- **Modelo de dados e migration (`20261207045908_Notificacoes`)**:
  - Entidade `Notificacao` (`TipoNotificacao`: `CANCELAMENTO_RESERVA`, `CONFIRMACAO_INSCRICAO`, `LEMBRETE_24H`, `LEMBRETE_1H`, `ALTERACAO_RESERVA`; tabela `notificacao`, restrição `ck_notificacao_tipo`, chaves estrangeiras restritivas para `usuario`, `reserva` e `inscricao`, índices `ix_notificacao_usuario_enviada`, `ix_notificacao_nao_lidas`, `ix_notificacao_pendentes`, `ix_notificacao_reserva`, `ix_notificacao_inscricao` e índice único parcial `ux_notificacao_inscricao_tipo` em `(inscricao_id, tipo)` para `CONFIRMACAO_INSCRICAO`, `LEMBRETE_24H` e `LEMBRETE_1H`).
  - Visibilidade ao usuário controlada por `enviada_em IS NOT NULL`: avisos de confirmação, cancelamento e alteração de sala já são gravados com `enviada_em` preenchido na mesma transação da ação; lembretes nascem com `enviada_em = null` e `agendada_para` no fuso `America/Sao_Paulo`.
- **RF29–RF31 — API de notificações do usuário (`NotificacoesController`, `INotificacaoService`, `NotificacaoService`, `INotificacaoRepository`, `NotificacaoRepository`, `Contracts/Notificacoes.cs`)**:
  - `GET /api/notificacoes` (qualquer perfil autenticado; filtros `somenteNaoLidas`, `pagina` de `1` a `100.000` e `tamanho` de `1` a `100`): lista paginada das notificações enviadas do próprio usuário ordenadas por `enviadaEm desc, id desc`.
  - `GET /api/notificacoes/contagem`: retorna `{ naoLidas }` para o contador do sino.
  - `POST /api/notificacoes/{id}/lida`: marca a notificação como lida de forma idempotente (`lida = true`, `lidaEm`), retornando `404` se inexistente, não enviada ou pertencente a outro usuário.
  - `POST /api/notificacoes/lidas`: marca todas as notificações enviadas não lidas do usuário e retorna `{ marcadas }`.
- **Geração de avisos, lembretes, motivo opcional e contagens (`Avisos.cs`, `InscricaoService`, `ReservaService`, `SalaService`, `UsuarioService`)**:
  - `Avisos`: formatação das mensagens no fuso `America/Sao_Paulo` e validação de `MotivoRequest` (`motivo` opcional até `200` caracteres, sem caractere nulo).
  - Confirmação e lembretes na inscrição (`InscricaoService`): grava `CONFIRMACAO_INSCRICAO` já enviada e agenda `LEMBRETE_24H` e `LEMBRETE_1H` (apenas os ainda não vencidos) na mesma transação; cancelar a própria inscrição remove apenas os lembretes pendentes, sem gerar avisos.
  - Avisos de cancelamento e mudança de sala (`ReservaService`, `SalaService`, `UsuarioService`): cancelamento de reserva, desativação de sala e inativação/alteração de perfil de professor removem lembretes pendentes (`RemoverLembretesPendentesAsync` com trava em ordem de `id`) e gravam `CANCELAMENTO_RESERVA` para os inscritos ativos na mesma transação; quando a ação é do `ADMIN` (cancelar reserva ou desativar sala), o professor responsável também recebe `CANCELAMENTO_RESERVA`. Alterar a sala de uma reserva com inscritos grava `ALTERACAO_RESERVA` aos inscritos ativos.
  - Motivo opcional do `ADMIN`: `POST /api/reservas/{id}/cancelar` e `POST /api/salas/{id}/desativar` aceitam corpo opcional `{ motivo }` (ignorado se enviado por `PROFESSOR` ao cancelar a própria reserva).
  - Contagens para diálogos (`DesativacaoResponse`, `SalaDesativadaResponse`, `UsuarioAtualizadoResponse`): `GET /api/salas/{id}/desativacao` e `GET /api/usuarios/{id}/desativacao` passam a informar `inscritosAtivos` e `professoresAvisados`; respostas de desativação de sala e atualização de usuário passam a retornar `inscricoesCanceladas`.
- **Processador de lembretes em segundo plano (`Background/ProcessadorDeLembretes.cs`, `Background/NotificacoesOptions.cs`, `Program.cs`)**:
  - `BackgroundService` registrado quando `Notificacoes:ProcessadorAtivo` é `true` (padrão), executando via `PeriodicTimer` configurável por `Notificacoes:IntervaloSegundos` (padrão `30` s).
  - Processa lotes de `200` lembretes vencidos com `FOR UPDATE SKIP LOCKED` (`TravarLembretesVencidosAsync`), garantindo envio único entre múltiplas instâncias, remontando a mensagem com a sala atual da reserva e descartando lembretes cuja reserva foi cancelada, inscrição foi cancelada ou atividade já começou.

#### Frontend — Notificações e diálogos com contagens (`frontend/` — `feature/notificacoes`)
- **Sino no cabeçalho e painel (`components/Notificacoes.tsx`, `components/Sessao.tsx`, `app/globals.css`)**:
  - Componente `Sino` para qualquer usuário autenticado, consultando `/api/notificacoes/contagem` a cada `30` s (pausado quando a aba está oculta e atualizado ao recuperar foco/visibilidade ou após marcações via evento `uam:notificacoes-alteradas`).
  - Painel suspenso com as `5` notificações mais recentes, destaque visual para não lidas (`.nao-lida` e selo `Nova`), ações de marcar uma ou todas como lidas, link contextual (`Ver minhas inscrições` ou `Ver minhas reservas`), estados de carregamento, vazio e erro com `Tentar novamente`, e link para `/notificacoes`.
  - Acessibilidade do sino: `aria-expanded`, `aria-controls`, `aria-label` dinâmico com contagem, região `role="status"` `aria-live="polite"` anunciando apenas novos aumentos, fechamento com `Esc` ou clique fora devolvendo foco ao botão do sino e gerenciamento de foco ao abrir o painel ou marcar notificação como lida.
- **Página `/notificacoes` (`app/notificacoes/page.tsx`)**:
  - Listagem completa paginada (`20` itens por página) protegida por `RequerLogin`, com filtro `Somente não lidas`, botão `Marcar todas como lidas` e ajuste de página caso marcar como lida esvazie a última página filtrada.
- **Diálogos com contagens e motivo (`components/Confirmacao.tsx`, `components/Reservas.tsx`, `app/salas/page.tsx`, `app/usuarios/page.tsx`, `lib/api.ts`)**:
  - Novo componente `AvisoInscritos` e ampliação dos diálogos de confirmação ao cancelar reserva, desativar sala e inativar/mudar perfil de professor para informar quantos inscritos ativos serão cancelados e avisados (e quantos professores responsáveis serão avisados pela ação do `ADMIN`).
  - Campo opcional `Motivo (opcional)` (até `200` caracteres) nos diálogos de cancelamento de reserva pelo `ADMIN` e de desativação de sala, além da exibição de inscrições canceladas no retorno das ações de sala e usuário.

#### Testes — Notificações (`backend/Uam.Tests` — `feature/notificacoes`)
- `NotificacoesTests` e ajuste em `ApiFactory` (`Notificacoes:ProcessadorAtivo=false`): testes de integração cobrindo confirmação e lembretes ocultos até o envio, disparo no fuso `America/Sao_Paulo`, descarte após início/cancelamento, cascatas de sala e professor, mudança de sala com reflexo no lembrete, motivo opcional (incluindo caractere nulo, pontos e envio por professor), marcação de leitura restrita ao dono (`404` para terceiros), paginação/autorização e concorrência de múltiplos processadores em paralelo sem duplicidade.

#### Backend — Inscrições e filtros (`backend/Uam.Api` — `feature/inscricoes`)
- **Modelo de dados e migration (`20261207041733_Inscricoes`)**:
  - Entidade `Inscricao` (`StatusInscricao`: `ATIVA`, `CANCELADA`; tabela `inscricao`, restrição `ck_inscricao_status`, índice `IX_inscricao_usuario_id_status` e índice único parcial `ux_inscricao_ativa` em `(reserva_id, usuario_id)` com filtro `status = 'ATIVA'`). Reinscrever-se após cancelar cria uma nova linha, mantendo o histórico.
- **RF19 e RF33 — Reservas disponíveis e professores ativos (`InscricoesController`, `ProfessoresController`)**:
  - `GET /api/reservas/disponiveis` (`ALUNO`, `PROFESSOR`): lista reservas confirmadas que ainda não começaram, ordenadas por `data`, `horaInicio` e `id`, com paginação (`pagina` de `1` a `100.000` e `tamanho` de `1` a `100`), filtros combináveis (`de`, `ate`, `tipoAtividadeId`, `professorId`, `somenteComVagas`) e campos `inscritos`, `vagas`, `lotada`, `inscrito`, `inscricaoId` e `responsavel`.
  - `GET /api/professores` (`ProfessoresController`, autenticado): lista leve (`id`, `nome`, sem e-mail) de professores ativos ordenada por nome para o filtro de reservas disponíveis.
- **RF20–RF22 — Inscrição com controle de lotação, conflito e concorrência (`InscricaoService`, `InscricaoRepository`)**:
  - `POST /api/reservas/{reservaId}/inscricoes` (`ALUNO`, `PROFESSOR` ativos; `ADMIN` recebe `403`): valida reserva confirmada e ainda não iniciada (`Relogio`), impede inscrição do professor responsável na própria reserva e duplicidade ativa (`409`), verifica lotação (`LimiteParticipantes`, sem contar o professor) e conflito de horário com inscrições ativas ou reservas confirmadas como professor (horários encostados permitidos), serializando com trava por usuário (`pg_advisory_xact_lock`) e trava na linha da reserva em ordem fixa para evitar deadlock.
- **RF23–RF25 — Cancelamento, minhas inscrições e participantes (`InscricoesController`)**:
  - `POST /api/inscricoes/{id}/cancelar` (próprio inscrito): cancelamento idempotente por status (`CANCELADA`, `canceladaEm`) permitido até `2` horas antes do início da reserva (`409` após o prazo ou se já começou; `403` para inscrição de outro usuário).
  - `GET /api/inscricoes/minhas` (`ALUNO`, `PROFESSOR`): filtros `de`, `ate` e `status`, retornando `podeCancelar` e `cancelavelAte`.
  - `GET /api/reservas/{reservaId}/participantes` (`PROFESSOR` responsável ou `ADMIN`): retorna total de inscritos ativos, vagas e participantes (`inscricaoId`, `usuarioId`, `nome`, `email`, `perfil`, `inscritoEm`), com `403` para outros usuários.
- **Cascatas e tratamento de deadlock (`InscricaoRepository`, `DeadlockExceptionHandler`)**:
  - Cancelamento em cascata de inscrições ativas na mesma transação ao cancelar reserva, desativar sala, inativar/alterar perfil de professor ou inativar/alterar usuário para `ADMIN` (apenas futuras no caso do usuário), travando as inscrições afetadas em ordem de `id` (`FOR UPDATE`) e convertendo eventuais deadlocks em `409 Conflict` via `DeadlockExceptionHandler`.

#### Frontend — Inscrições e participantes (`frontend/` — `feature/inscricoes`)
- **Telas e navegação (`/reservas-disponiveis`, `/inscricoes`)**:
  - Itens de menu (`Sessao.tsx`) e cartões de atalho (`app/page.tsx`) para `Reservas disponíveis` e `Minhas inscrições` restritos a `ALUNO` e `PROFESSOR` via `RequerPerfil`.
  - `/reservas-disponiveis` (`app/reservas-disponiveis/page.tsx`): listagem paginada com filtros por período, tipo de atividade, professor e `somenteComVagas`, selos de situação/lotação, confirmação ao inscrever/cancelar e ocultação do botão de cancelamento após o prazo de 2h (com aviso em `lib/datas.ts`).
  - `/inscricoes` (`app/inscricoes/page.tsx`): acompanhamento com filtros por período e status (`ATIVA`/`CANCELADA`), exibição do prazo limite (`Cancelamento até dd/MM às HH:mm`) e cancelamento com confirmação.
- **Participantes e reserva do professor (`components/Participantes.tsx`, `components/Reservas.tsx`, `components/FormularioReserva.tsx`)**:
  - Diálogo `Participantes` acessível pelo botão `Participantes` em `TabelaReservas` (para professor responsável e `ADMIN`) e exibição da contagem `inscritos de limite` na tabela.
  - `FormularioReserva` bloqueia edição de data, início e fim quando há inscritos ativos e define o limite mínimo igual ao total de inscritos.

#### Refatoração em camadas e arquitetura (`refactor/arquitetura-mvc`)
- **Camadas `Controller → Serviço → Repositório → banco`**:
  - Introduzida `ApiControllerBase` e `Resultado<T>`/`Erro` (`Services/Resultado.cs`) para tradução uniforme de erros de negócio em `400`/`401`/`403`/`404`/`409`.
  - Interfaces extraídas em arquivos separados em `Domain/Service/` (`IAuthService`, `IUsuarioService`, `ISolicitacaoService`, `ISalaService`, `IReservaService`, `IInscricaoService`) e `Domain/Repository/` (`IUnidadeDeTrabalho`, `ITransacao`, `FalhaGravacao`, `IUsuarioRepository`, `ISolicitacaoRepository`, `ISalaRepository`, `IReservaRepository`, `IInscricaoRepository`), com implementações em `Services/` e `Repositories/`.
- **Testes de arquitetura (`backend/Uam.Tests/ArquiteturaTests.cs`)**:
  - Verificações automatizadas garantindo que controllers não referenciam `AppDbContext`, EF Core, Npgsql ou repositórios (dependem apenas de serviços) e que serviços não usam EF Core, Npgsql, `AppDbContext` nem repositórios concretos.

#### Infraestrutura, CI/CD e health check (`feature/infra` e `feature/inscricoes`)
- **Rota `GET /health` (`BancoHealthCheck.cs`, `Program.cs`, `HealthTests.cs`)**:
  - Endpoint anônimo de saúde que testa conexão com o PostgreSQL via `CanConnectAsync`, retornando `200 Healthy` ou `503 Unhealthy` sem expor detalhes internos.
- **Workflows do GitHub Actions (`.github/workflows/ci.yml`, `.github/workflows/deploy.yml`)**:
  - `ci.yml`: dispara em `pull_request` e `push` (`develop`, `homolog`, `main`), executando `dotnet test backend/Uam.slnx` com serviço `postgres:17` (`UAM_TEST_DB`) e `npm ci` + `npm run build` no `frontend`.
  - `deploy.yml`: dispara em `push` para `develop`/`homolog` e `workflow_dispatch` (para promoção/rollback de `prod`), validando entradas e acionando os scripts do servidor em runner `self-hosted` (`uam-server`).
- **Documentação de infraestrutura (`Documentação/infraestrutura.md`)**:
  - Documentação completa da arquitetura de ambientes (`dev`, `homolog`, `prod` em servidor local com Docker Compose), fluxo de CI/CD, promoção manual e rollback, rota `/health` e healthchecks, backups/retenção, segurança e limitações assumidas.

#### Testes — Inscrições (`backend/Uam.Tests` — `feature/inscricoes`)
- Testes de integração em `InscricoesTests`, `InscricoesCascatasTests` e `PaginacaoDisponiveisTests` cobrindo autorização, regras de inscrição/cancelamento, paginação extrema, concorrência de lotação e conflito de horário, conflito simétrico do professor, trava de alteração de reserva com inscritos e cascatas concorrentes sem deadlock.

#### Backend — Reservas (`backend/Uam.Api` — `feature/reservas`)
- **Modelo de dados, fuso e migration (`Reservas`)**:
  - Entidades `TipoAtividade` (tabela `tipo_atividade`, índice único `ux_tipo_atividade_nome`, seed fixo: `Aula`, `Workshop`, `Monitoria`) e `Reserva` (tabela `reserva`, restrições `ck_reserva_horario`, `ck_reserva_limite`, `ck_reserva_status`), além de `Relogio` no fuso fixo `America/Sao_Paulo` com `TimeProvider` substituível nos testes (`ApiFactory.Tempo`).
  - Migration `20261204155804_Reservas` com extensão `btree_gist` e *exclusion constraints* `ex_reserva_sala` e `ex_reserva_professor` impedindo sobreposição de reservas `CONFIRMADA` sob concorrência (intervalo `[início, fim)`, permitindo horários encostados).
- **RF10 e RF18 — Disponibilidade e agenda (`SalasController`)**:
  - `GET /api/salas/disponibilidade` (`PROFESSOR`, `ADMIN`): lista salas ativas sem reserva confirmada no período (`data`, `horaInicio`, `horaFim`, filtros opcionais `tipoSalaId`, `capacidadeMinima` e `ignorarReservaId`).
  - `GET /api/salas/{id}/agenda?data=` (`PROFESSOR`, `ADMIN`): retorna reservas confirmadas da sala na data ordenadas por horário de início.
- **RF11–RF17 e RF34 — Reservas e tipos de atividade (`ReservasController`, `TiposAtividadeController`)**:
  - `GET /api/tipos-atividade` (autenticado).
  - `POST /api/reservas` (`PROFESSOR`): valida sala ativa, tipo de atividade, horários sem segundos, `horaFim > horaInicio`, limite entre `1` e capacidade da sala, início futuro e antecedência de 6h no mesmo dia; serializa concorrência com *advisory lock* por professor (`pg_advisory_xact_lock`) e trava de linha da sala (`FOR NO KEY UPDATE`).
  - `PUT /api/reservas/{id}` (`PROFESSOR` responsável): alteração sem antecedência de 6h, mantendo data/início quando em andamento, bloqueando reservas canceladas/encerradas e com controle otimista via `atualizadoEm` (`409`).
  - `POST /api/reservas/{id}/cancelar` (`PROFESSOR` responsável ou `ADMIN`): cancelamento idempotente por status (`CANCELADA`), recusando reservas encerradas (`409`).
  - `GET /api/reservas/{id}` (`PROFESSOR`, `ADMIN`) e `GET /api/reservas/minhas` (`PROFESSOR`, filtros `de`, `ate`, `status` e `salaId`).
- **Previsão e reflexo em salas e usuários (`SalasController`, `UsuariosController`)**:
  - `GET /api/salas/{id}/desativacao` e `GET /api/usuarios/{id}/desativacao` (`ADMIN`) informam quantas reservas futuras seriam canceladas.
  - `POST /api/salas/{id}/desativar` e `PUT /api/usuarios/{id}` (ao inativar ou mudar perfil de professor) cancelam apenas reservas futuras na mesma transação, retornando `reservasCanceladas` (`SalaDesativadaResponse`, `UsuarioAtualizadoResponse`).
  - `PUT /api/salas/{id}` bloqueia com `409 Conflict` a redução de capacidade abaixo do limite de reservas futuras confirmadas, listando as impeditivas.

#### Frontend — Reservas (`frontend/` — `feature/reservas`)
- **Navegação e telas (`/reservas`, `/disponibilidade`, `/agenda`)**:
  - Menu e atalhos na inicial (`Sessao.tsx`, `app/page.tsx`) para `Minhas reservas` e `Disponibilidade` (`PROFESSOR`) e `Agenda` (`PROFESSOR` e `ADMIN`), protegidos por `RequerPerfil`; selos `CONFIRMADA`/`CANCELADA` (`Estados.tsx`) e utilitários de fuso/horário (`lib/datas.ts`, `lib/api.ts`).
  - Telas de criação/edição/cancelamento e filtros (`app/reservas/page.tsx`), busca de salas livres com atalho `Reservar` respeitando antecedência de 6h (`app/disponibilidade/page.tsx`) e agenda diária por sala com cancelamento pelo admin ou dono (`app/agenda/page.tsx`).
- **Componentes e confirmações (`Confirmacao.tsx`, `FormularioReserva.tsx`, `Reservas.tsx`, `salas/page.tsx`, `usuarios/page.tsx`)**:
  - Diálogo modal nativo (`Confirmacao`) ao cancelar reserva, desativar sala e inativar/alterar perfil de professor com reservas futuras, informando a quantidade afetada.

#### Testes — Reservas (`backend/Uam.Tests` — `feature/reservas`)
- Testes de integração em `ReservasTests` e `ReservasCoberturaTests` cobrindo autorização (`401`/`403`), `404`, limites/`Trim`, regra das 6h no fuso `America/Sao_Paulo`, conflitos e concorrência na criação/edição, cancelamento, reserva em andamento em sala desativada (`409`), deadlock em troca cruzada (`409`), filtros de `minhas`/agenda/disponibilidade, bloqueio de redução de capacidade, cancelamento de futuras ao desativar sala ou inativar/rebaixar professor e restrições do banco.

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
- **`UsuarioService.cs`, `SolicitacaoService.cs`, `UsuarioRepository.cs`, `SolicitacaoRepository.cs`, `InscricaoRepository.cs`, `UnidadeDeTrabalho.cs` e `Program.cs` (`feature/conta`)**: unificada a cascata de cancelamento de reservas e inscrições futuras (`CancelarAtividadesAsync`) entre inativação e exclusão lógica com retorno das contagens em `ExclusaoResponse`; ocultadas contas `EXCLUIDO` de `GET /api/usuarios` e suas solicitações pendentes de `GET /api/solicitacoes`; bloqueadas alterações, redefinição de senha e análise de solicitações sobre contas excluídas (`409`, serializando `SolicitacaoService.AnalisarAsync` com `TravarEdicaoAsync`); registrado `IPedidoSenhaRepository` em `Program.cs`.
- **`README.md` (`feature/conta`)**: atualizada a seção `Implementado até aqui` para incluir `RF26–RF28` (todos os 34 requisitos), adicionadas as novas rotas de recuperação de senha, pedidos de senha, pré-visualização e exclusão de conta/usuário na tabela da API, e documentadas as regras de recuperação pelo administrador, exclusão lógica apenas pela flag `EXCLUIDO` (sem anonimização), cascatas, proteção do último administrador e limitações conhecidas.
- **`frontend/` (`feature/conta`)**: atualizados `app/login/page.tsx`, `app/usuarios/page.tsx`, `components/Sessao.tsx`, `components/Confirmacao.tsx`, `lib/api.ts` e `app/globals.css` para fluxo de recuperação de senha, pedidos pendentes e definição de senha, exclusão de conta/usuário com prévia de impactos, estado `excluida` na sessão e novos tipos `Exclusao` e `PedidoSenha`.
- **`InscricaoService.cs`, `ReservaService.cs`, `SalaService.cs`, `UsuarioService.cs` e `Contracts/Reservas.cs` (`feature/notificacoes`)**: integrados à gravação de notificações e remoção de lembretes pendentes na mesma transação das ações; adicionados o parâmetro opcional `motivo` em `CancelarAsync`/`DesativarAsync` e os campos `inscritosAtivos`, `professoresAvisados` e `inscricoesCanceladas`.
- **`Relogio.cs` (`feature/notificacoes`)**: adicionado `ParaUtc(DateTime)` para conversão de horários locais (`America/Sao_Paulo`) para UTC no agendamento de lembretes.
- **`README.md` (`feature/notificacoes`)**: atualizados o resumo de funcionalidades e `Implementado até aqui` (`RF29–RF31`, no sistema, sem e-mail), a tabela da API com as rotas de notificações, `motivo` opcional e `/desativacao`, e a lista de regras de notificações, lembretes e configuração do processador (`Notificacoes__IntervaloSegundos`, `Notificacoes__ProcessadorAtivo`).
- **Controllers e serviços existentes (`refactor/arquitetura-mvc`)**: `AuthController`, `SolicitacoesController`, `UsuariosController`, `SalasController` e `ReservasController` passaram a herdar `ApiControllerBase` e delegar regras de negócio e transações aos serviços via interfaces (`Domain/Service/`) e repositórios (`Domain/Repository/`), registrados por injeção de dependência em `Program.cs`.
- **`ReservaService.cs`, `SalaService.cs`, `UsuarioService.cs` e `Contracts/Reservas.cs` (`feature/inscricoes`)**: `ReservaResponse` passou a incluir `inscritos` (contagem de inscrições ativas); `PUT /api/reservas/{id}` passou a bloquear alteração de data/horário ou redução de limite abaixo dos inscritos ativos (`409`) e a verificar conflito com inscrições do professor (`POST` e `PUT`); `ReservaService`, `SalaService` e `UsuarioService` passaram a cancelar em cascata as inscrições ativas correspondentes.
- **`README.md` (`refactor/arquitetura-mvc`, `feature/inscricoes`)**: adicionada a seção `Arquitetura (backend)` e o link para `Documentação/infraestrutura.md`; reestruturado para fluxo exclusivamente em Docker Compose (`docker compose up --build`), remoção da seção de desenvolvimento local sem Docker, atualização de variáveis do Compose, inclusão de `UAM_TEST_DB`/CI em `Verificação` e documentação das rotas e regras de inscrições (`RF19–RF25`, `RF33`).
- **`frontend/` (`feature/inscricoes`)**: atualizados `app/page.tsx`, `components/Sessao.tsx`, `components/Reservas.tsx`, `components/FormularioReserva.tsx`, `components/Estados.tsx`, `components/Confirmacao.tsx`, `lib/api.ts`, `lib/datas.ts` e `app/globals.css` para navegação de inscrições, contagem/visualização de participantes e travas de alteração de reserva com inscritos e de prazo de cancelamento.
- **`SalasController.cs` e `UsuariosController.cs` (`feature/reservas`)**: integrados a `Relogio` e às travas transacionais para validar capacidade contra reservas futuras e cancelar reservas futuras ao desativar sala ou inativar/rebaixar professor.
- **`README.md` (`feature/reservas`)**: documentadas as rotas de reservas, disponibilidade, agenda, tipos de atividade e previsão de desativação (`RF10–RF18`, `RF34`), o campo `atualizadoEm` em `PUT /api/reservas/{id}` e as regras de reservas.
- **`frontend/app/globals.css` (`feature/reservas`)**: adicionados estilos de `textarea`, campo `.inteiro`, diálogo modal (`dialog`), `.quando`, `.descricao` e `.quebra`.
- **UI/UX das telas existentes (`frontend/`)**:
  - Início (`app/page.tsx`): título padronizado e cartões de atalho para `Salas`, `Solicitações` e `Usuários` conforme o perfil do usuário.
  - Login e Cadastro (`app/login/page.tsx`, `app/cadastro/page.tsx`): formulários em painel estreito (`.painel.estreito`), destaque de aviso de sessão encerrada (`.aviso`) e textos de carregamento nos botões (`Entrando…`, `Enviando…`).
  - Solicitações e Usuários (`app/solicitacoes/page.tsx`, `app/usuarios/page.tsx`): filtros rotulados em painel, estados padronizados (`Carregando`, `Selo`, `.vazio`), tabelas responsivas em cartões com `data-rotulo`, botão de rejeição com estilo `.perigo`, `aria-label` nas ações de edição e foco automático no campo de nome ao editar usuário.
- **Validação em português (`backend/Uam.Api/Validacao/MensagensEmPortugues.cs`)**: incluída tradução padrão para `RangeAttribute` (`"O campo {0} deve estar entre {1} e {2}."`).
- **`README.md`**: adicionadas as rotas de tipos de sala e salas (`RF06–RF09`, `RF32`) e atualizada a nota de concorrência (`atualizadoEm`) para incluir `PUT /api/salas/{id}`, além das instruções iniciais de Docker Compose, desenvolvimento local, credenciais padrão de desenvolvimento do administrador base, tabela de variáveis de ambiente, rotas `RF01–RF05` e comandos de verificação e migrations.

### Corrigido
- **Conferência de senha fora da trava de edição na exclusão da própria conta (`Services/UsuarioService.cs`, `Integracao/ContaTests.cs` — revisão `feature/conta`)**: validação da senha atual (PBKDF2) movida para antes de `TravarEdicaoAsync` em `ExcluirPropriaContaAsync` (com nova conferência após a trava apenas se `SenhaHash` tiver mudado), evitando que tentativas com senha incorreta enfileirem as demais operações de usuários, acompanhada de testes determinísticos com inspeção da fila na trava em `ContaTests`.
- **Aviso de confirmação de identidade, foco após erro e aviso único de conta excluída (`components/Senhas.tsx`, `components/Confirmacao.tsx`, `components/Sessao.tsx`, `app/login/page.tsx`, `app/usuarios/page.tsx`, `app/conta/page.tsx` — revisão `feature/conta`)**: exibido alerta na seção `Pedidos de senha` orientando o administrador a confirmar a identidade de quem pediu antes de informar a nova senha; restaurado o foco ao primeiro campo ou botão após erro no diálogo (`Confirmacao`) e ao título da página quando a linha do usuário é removida após exclusão recusada por conta alterada; garantida exibição única do aviso `"Sua conta foi excluída."` na tela de login (`avisoExclusaoVisto`).
- **Motivo com caractere nulo ou apenas pontuação (`Contracts/Notificacoes.cs`, `Services/Avisos.cs` — revisão `feature/notificacoes`)**: aplicado `[SemCaractereNulo]` em `MotivoRequest.Motivo` para retornar `400 Bad Request` sem alterar dados, e ajustado `ComMotivo` para ignorar motivos compostos apenas por pontos ou espaços (evitando trecho `"Motivo: ."` vazio no aviso).
- **Aviso ao professor sem inscritos e foco/contagem do sino (`components/Reservas.tsx`, `components/Notificacoes.tsx` — revisão `feature/notificacoes`)**: exibido o aviso de que o professor responsável será notificado ao cancelar reserva como `ADMIN` mesmo quando há `0` inscritos; restringido `aria-controls` no sino ao estado aberto, adicionado gerenciamento de foco ao abrir/fechar o painel e ao marcar item como lido, e unificada a recontagem entre os eventos `focus` e `visibilitychange` (`contarSeVelha` com intervalo mínimo de `2` s).
- **Filtro de salas em Minhas reservas (`app/reservas/page.tsx` — `P2-1`)**: incluídas no filtro as salas desativadas em que o professor possui reservas.
- **Reserva em andamento em sala desativada (`ReservasController.cs`, `Contracts/Reservas.cs`, `components/Reservas.tsx` — `P2-2`)**: bloqueada a alteração no backend (`409`) com retorno de `salaAtiva` e ocultação do botão `Editar` na tela com explicação ao usuário.
- **Deadlock em troca cruzada de salas (`ReservasController.cs`, `Data/DbErrors.cs` — `P3-1`)**: erro de deadlock do PostgreSQL tratado e retornado como `409 Conflict` em vez de `500`.
- **Parâmetros da disponibilidade em Minhas reservas (`app/reservas/page.tsx` — `P3-2`)**: query string limpa após leitura inicial para não reabrir o formulário ao recarregar a página.
- **Acessibilidade, tabela e documentação (`Confirmacao.tsx`, `Reservas.tsx`, `README.md` — `R-A1`, `R-A3`, `P3-3`)**: restaurado o foco para o botão de origem ao fechar diálogos de confirmação, aplicada largura mínima (`.nome`) na coluna `Sala` em Minhas reservas e ajustada a pontuação no `README.md`.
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
