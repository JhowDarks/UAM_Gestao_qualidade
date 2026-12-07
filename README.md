# UAM_Gestao_qualidade

Projeto para a aula de Gestão de Qualidade da Anhembi Morumbi.

## Sobre o projeto

Sistema de **reservas de salas** para uma instituição de ensino. Professores reservam salas para atividades (aulas, workshops, monitorias) e alunos e professores se inscrevem nessas atividades. O sistema evita conflitos de horário e mantém os participantes informados por notificações.

## Perfis de usuário

| Perfil | O que pode fazer |
|---|---|
| **Administrador** | Aprova ou rejeita perfis solicitados, gerencia usuários, cadastra, altera e desativa salas |
| **Professor** | Consulta a disponibilidade das salas, cria, altera e cancela reservas, consulta os participantes |
| **Aluno** | Consulta reservas disponíveis, inscreve-se e cancela inscrições |

Todo usuário se cadastra informando o perfil desejado (aluno ou professor). O acesso só é liberado depois da aprovação do administrador.

## Funcionalidades

- **Cadastro e autenticação**: cadastro com aprovação de perfil, login, recuperação de senha, exclusão de conta e controle de acesso por perfil.
- **Salas**: cadastro com nome, tipo, capacidade e localização, além de alteração, desativação, consulta e busca por critérios.
- **Reservas**: criação para qualquer data futura, com verificação de conflito de sala e do professor responsável. Também há alteração, cancelamento, agenda da sala e filtros.
- **Inscrições**: inscrição com controle de vagas e de conflito de horário, cancelamento até 2 horas antes do início e consulta de participantes.
- **Notificações**: avisos no sistema (sem e-mail) de cancelamento de reserva, alteração de sala, confirmação de inscrição e lembretes 24h e 1h antes da atividade.

## Regras de negócio principais

- Uma sala não pode ter duas reservas ao mesmo tempo.
- Um professor não pode ser responsável por duas reservas simultâneas.
- Uma reserva não aceita inscrições além do limite de participantes.
- Um usuário não pode se inscrever em duas reservas com horários conflitantes.
- Salas desativadas não recebem novas reservas.

## Arquitetura (backend)

MVC em camadas: **Controller → Serviço → Repositório → banco**.

- `Controllers/`: recebem a requisição, validam o formato, chamam o serviço e devolvem o HTTP. Não conhecem `AppDbContext`, EF Core nem Npgsql (um teste de arquitetura garante isso).
- `Domain/Service/` e `Domain/Repository/`: as interfaces (contratos) dos serviços e dos repositórios, um arquivo por interface. Controllers e serviços dependem só delas.
- `Services/`: regras de negócio e transações. Devolvem `Resultado<T>`/`Erro`, que o controller traduz em 400/401/403/404/409.
- `Repositories/`: única camada que acessa o banco (LINQ/EF, travas consultivas, concorrência, restrições).
- Model: `Domain/` (entidades) e `Contracts/` (DTOs). View: o frontend Next.js.

## Documentação

- [Histórias de usuário](Documentação/user_stories.md): os 34 requisitos funcionais (RF01 a RF34).
- [Modelo entidade-relacionamento](Documentação/modelo_er.md): diagrama, entidades, cardinalidades e regras de integridade.
- [Infraestrutura e CI/CD](Documentação/infraestrutura.md): fluxo de integração contínua, deploy nos ambientes, health check e backups.

## Como rodar

Implementado até aqui: usuários e perfis (RF01 a RF05), salas (RF06 a RF09 e RF32), reservas (RF10 a RF18 e RF34), inscrições e filtros (RF19 a RF25 e RF33) e notificações no sistema, sem e-mail (RF29 a RF31).

Pré-requisito: Docker com Compose v2.

### Tudo em Docker

```sh
docker compose up --build
```

Sobe o PostgreSQL, a API e o frontend em http://localhost:3000 (só o frontend é publicado; a API é acessada por ele em `/api`). As migrations e o administrador base são aplicados na inicialização. `docker compose down` para os serviços e `docker compose down -v` também apaga os dados.

### Administrador base

| E-mail | Senha |
|---|---|
| `admin@uam.local` | `Admin@123` |

**Apenas para uso local.** O administrador é criado na inicialização só se não houver nenhum administrador ativo (e o e-mail estiver livre); mudar o e-mail ou a senha configurados depois não altera contas já criadas.

### Configuração

Os padrões do `docker-compose.yml` servem **apenas para uso local**. Em implantações fora desse padrão, defina as variáveis de ambiente explicitamente.

| Variável | Uso |
|---|---|
| `JWT_KEY` | Chave de assinatura do JWT repassada para `Jwt__Key` (mínimo de 32 caracteres) |
| `ADMIN_EMAIL`, `ADMIN_SENHA`, `ADMIN_NOME` | Credenciais e nome do administrador base repassados para `Admin__*` |
| `ConnectionStrings__Default` | Conexão com o PostgreSQL (no Compose, aponta para o serviço `db`) |
| `BACKEND_URL` | Endereço da API usado pelo frontend (no Docker é `http://backend:8080`, definido no `docker-compose.yml` para o build) |

### API

| Rota | Acesso | Requisito |
|---|---|---|
| `POST /api/auth/registro` | público | RF01 |
| `POST /api/auth/login` | público | RF03 |
| `GET /api/auth/me` | autenticado | RF03 |
| `GET /api/solicitacoes`, `POST /api/solicitacoes/{id}/aprovar` e `/rejeitar` | ADMIN | RF02 |
| `GET /api/usuarios`, `GET` e `PUT /api/usuarios/{id}` | ADMIN | RF04 |
| `GET /api/usuarios/{id}/desativacao` (reservas futuras e inscritos ativos afetados) | ADMIN | RF04, RF29 |
| `GET /api/tipos-sala` | autenticado | RF06, RF32 |
| `GET /api/salas` (filtros `nome`, `tipoSalaId`, `capacidadeMinima`, `ativa`), `GET /api/salas/{id}` | autenticado (não ADMIN vê só as ativas) | RF09, RF32 |
| `POST /api/salas`, `PUT /api/salas/{id}` | ADMIN | RF06, RF07 |
| `GET /api/salas/{id}/desativacao` (reservas futuras, inscritos ativos e professores avisados) | ADMIN | RF08, RF29 |
| `POST /api/salas/{id}/desativar` (corpo opcional `{ "motivo" }`) e `/reativar` | ADMIN | RF08, RF29 |
| `GET /api/salas/disponibilidade` (`data`, `horaInicio`, `horaFim`; opcionais `tipoSalaId`, `capacidadeMinima`, `ignorarReservaId`) | PROFESSOR, ADMIN | RF10 |
| `GET /api/salas/{id}/agenda?data=` | PROFESSOR, ADMIN | RF18 |
| `GET /api/tipos-atividade` | autenticado | RF11 |
| `GET /api/professores` | autenticado | RF33 |
| `POST /api/reservas` | PROFESSOR | RF11–RF14 |
| `GET /api/reservas/{id}` | PROFESSOR, ADMIN | RF17, RF18 |
| `PUT /api/reservas/{id}` | PROFESSOR responsável | RF15 |
| `POST /api/reservas/{id}/cancelar` (corpo opcional `{ "motivo" }` quando `ADMIN`) | PROFESSOR responsável, ADMIN | RF16, RF29 |
| `GET /api/reservas/minhas` (filtros `de`, `ate`, `status`, `salaId`) | PROFESSOR | RF17, RF34 |
| `GET /api/reservas/disponiveis` (filtros `de`, `ate`, `tipoAtividadeId`, `professorId`, `somenteComVagas`, `pagina`, `tamanho`) | ALUNO, PROFESSOR | RF19, RF33 |
| `POST /api/reservas/{id}/inscricoes` | ALUNO, PROFESSOR | RF20–RF22 |
| `POST /api/inscricoes/{id}/cancelar` | ALUNO, PROFESSOR (próprio inscrito) | RF23 |
| `GET /api/inscricoes/minhas` (filtros `de`, `ate`, `status`) | ALUNO, PROFESSOR | RF24 |
| `GET /api/reservas/{id}/participantes` | PROFESSOR responsável, ADMIN | RF25 |
| `GET /api/notificacoes` (filtros `somenteNaoLidas`, `pagina`, `tamanho`) | autenticado | RF29–RF31 |
| `GET /api/notificacoes/contagem` (não lidas) | autenticado | RF29–RF31 |
| `POST /api/notificacoes/{id}/lida` | autenticado (próprio usuário) | RF29–RF31 |
| `POST /api/notificacoes/lidas` (marca todas como lidas) | autenticado | RF29–RF31 |

No `PUT /api/salas/{id}`, no `PUT /api/usuarios/{id}` e no `PUT /api/reservas/{id}`, o campo opcional `atualizadoEm` (o valor lido na consulta) faz a API responder 409 se o registro tiver sido alterado nesse intervalo.

Regras de reservas e inscrições (datas e horários no fuso America/Sao_Paulo):

- Não há sobreposição de sala nem de professor entre reservas confirmadas; encostar um horário no outro é permitido.
- Para criar uma reserva no mesmo dia, o início deve ser pelo menos 6 horas depois de agora. A antecedência não vale na alteração.
- Desativar uma sala, ou inativar ou mudar o perfil de um professor, cancela as reservas futuras correspondentes; a em andamento e as passadas permanecem.
- Uma reserva em andamento em sala desativada não pode ser alterada, somente cancelada (409).
- A capacidade de uma sala não pode ser reduzida abaixo do limite de uma reserva futura (409).
- Lotação e público: apenas `ALUNO` e `PROFESSOR` ativos podem se inscrever em reservas confirmadas que ainda não começaram, até atingir o limite de participantes (`409` quando lotada); `ADMIN` não se inscreve.
- O professor responsável não pode se inscrever na própria reserva (`409`).
- Conflito de horário: um usuário não pode ter duas inscrições ativas em horários sobrepostos (encostar horários é permitido) nem se inscrever em reserva sobreposta a uma reserva confirmada da qual seja o professor responsável; simetricamente, o professor não pode criar nem alterar reserva em horário no qual já esteja inscrito (`409`).
- Cancelamento de inscrição: permitido apenas ao próprio inscrito e até 2 horas antes do início da atividade (`409` após o prazo ou se já começou), mantendo o registro com status `CANCELADA`.
- Reserva com inscritos ativos: não pode ter data, horário de início nem horário de fim alterados (`409`), nem o limite reduzido abaixo da quantidade de inscrições ativas (`409`).
- Cascatas: cancelar uma reserva, desativar uma sala ou inativar/alterar o perfil de um professor cancela na mesma transação as inscrições ativas das reservas afetadas; inativar um usuário (ou torná-lo `ADMIN`) cancela suas inscrições ativas futuras.

Regras de notificações (somente no sistema, sem e-mail):

- Sem e-mail: as notificações existem apenas dentro do sistema (não há envio por e-mail nem notificações externas).
- Privacidade: cada usuário autenticado (`ADMIN`, `PROFESSOR` ou `ALUNO`) consulta, conta e marca como lidas apenas as próprias notificações já enviadas (`404` para notificação de outro usuário, inexistente ou ainda não enviada).
- Quem é avisado em cada situação:
  - Inscrição: o inscrito recebe confirmação imediata (`CONFIRMACAO_INSCRICAO`) na mesma transação.
  - Cancelamento de reserva: todos os inscritos ativos no momento recebem aviso (`CANCELAMENTO_RESERVA`), inclusive nas cascatas ao desativar sala ou inativar/alterar perfil de professor. O professor responsável também é avisado quando a ação é do `ADMIN` (cancelar reserva do professor ou desativar sala); quando o próprio professor cancela ou perde o perfil/é inativado, ele não é avisado.
  - Alteração de sala: ao mudar a sala de uma reserva com inscritos ativos, os inscritos recebem aviso (`ALTERACAO_RESERVA`) com a sala antiga e a nova (data e horário seguem bloqueados quando há inscritos).
  - Cancelar a própria inscrição ou inativar/tornar `ADMIN` um aluno: sem aviso a ninguém; os lembretes ainda não enviados são removidos.
- Lembretes de 24h e 1h: agendados na inscrição apenas para o inscrito (o professor responsável não recebe lembretes) e somente os que ainda não venceram (fuso `America/Sao_Paulo`). Ficam ocultos até o envio e só são entregues até o início da atividade se a reserva estiver `CONFIRMADA` e a inscrição `ATIVA`; se houver cancelamento ou se a atividade já tiver começado, os lembretes pendentes são removidos ou descartados.
- Processador em segundo plano: verifica lembretes vencidos a cada 30 segundos por padrão (`Notificacoes__IntervaloSegundos`), configurável também por `Notificacoes__ProcessadorAtivo` (`true` por padrão; `false` desativa), de forma idempotente e segura com múltiplas instâncias.
- Motivo opcional: ao cancelar reserva ou desativar sala, o `ADMIN` pode enviar `motivo` de até 200 caracteres (espaços nas pontas são removidos; em branco ou só pontos é omitido; acima de 200 caracteres ou com caractere nulo retorna `400`). Quando informado, o motivo entra no texto do aviso; se um `PROFESSOR` enviar `motivo` ao cancelar a própria reserva, ele é ignorado.

### Verificação

Os testes e o build rodam automaticamente no GitHub Actions (CI) a cada PR (`dotnet test backend/Uam.slnx` e `npm run build` no frontend). Para rodar os testes do backend, é preciso um PostgreSQL acessível, informado pela variável de ambiente `UAM_TEST_DB`.

Para criar novas migrations: `cd backend && dotnet tool restore && dotnet ef migrations add <Nome> --project Uam.Api -o Data/Migrations`.
