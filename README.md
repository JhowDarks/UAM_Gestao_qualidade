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
- **Notificações**: aviso de cancelamento de reserva, confirmação de inscrição e lembretes 24h e 1h antes da atividade.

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

### Tudo em Docker

```sh
docker compose up --build
```

Sobe o PostgreSQL, a API e o frontend em http://localhost:3000 (só o frontend é publicado; a API é acessada por ele em `/api`). As migrations e o administrador base são aplicados na inicialização. Credenciais e chave podem ser trocadas pelas variáveis `ADMIN_EMAIL`, `ADMIN_SENHA`, `ADMIN_NOME` e `JWT_KEY`; os padrões servem **apenas para uso local**. `docker compose down` para os serviços e `docker compose down -v` também apaga os dados.

O `docker-compose.yml` não publica a porta 5432; para desenvolver ou rodar os testes, suba um PostgreSQL à parte (veja abaixo).

## Desenvolvimento local

Implementado até aqui: usuários e perfis (RF01 a RF05), salas (RF06 a RF09 e RF32) e reservas (RF10 a RF18 e RF34).

Pré-requisitos: .NET SDK 10 com o ASP.NET Core (runtime e targeting pack), Node.js 24 ou superior e Docker (para o PostgreSQL).

```sh
# 1. PostgreSQL
docker run -d --name uam-db -p 127.0.0.1:5432:5432 \
  -e POSTGRES_USER=uam -e POSTGRES_PASSWORD=uam_dev -e POSTGRES_DB=uam_reservas \
  postgres:17-alpine

# 2. API em http://localhost:5080 (aplica as migrations e cria o administrador na inicialização)
cd backend
dotnet run --project Uam.Api

# 3. Frontend em http://localhost:3000 (em outro terminal)
cd frontend
npm ci
npm run dev
```

### Administrador base

| E-mail | Senha |
|---|---|
| `admin@uam.local` | `Admin@123` |

**Apenas para desenvolvimento local.** O administrador é criado na inicialização só se não houver nenhum administrador ativo (e o e-mail estiver livre); mudar o e-mail ou a senha configurados depois não altera contas já criadas.

### Configuração

Os padrões de desenvolvimento ficam em `backend/Uam.Api/appsettings.Development.json`. Fora do ambiente `Development` não há padrão: defina as variáveis.

| Variável | Uso |
|---|---|
| `ConnectionStrings__Default` | Conexão com o PostgreSQL |
| `Jwt__Key` | Chave de assinatura do JWT (mínimo de 32 caracteres) |
| `Admin__Email`, `Admin__Senha`, `Admin__Nome` | Administrador base |
| `BACKEND_URL` | Endereço da API usado pelo frontend (padrão `http://localhost:5080`; lido no build) |

### API

| Rota | Acesso | Requisito |
|---|---|---|
| `POST /api/auth/registro` | público | RF01 |
| `POST /api/auth/login` | público | RF03 |
| `GET /api/auth/me` | autenticado | RF03 |
| `GET /api/solicitacoes`, `POST /api/solicitacoes/{id}/aprovar` e `/rejeitar` | ADMIN | RF02 |
| `GET /api/usuarios`, `GET` e `PUT /api/usuarios/{id}` | ADMIN | RF04 |
| `GET /api/usuarios/{id}/desativacao` (reservas que seriam canceladas) | ADMIN | RF04 |
| `GET /api/tipos-sala` | autenticado | RF06, RF32 |
| `GET /api/salas` (filtros `nome`, `tipoSalaId`, `capacidadeMinima`, `ativa`), `GET /api/salas/{id}` | autenticado (não ADMIN vê só as ativas) | RF09, RF32 |
| `POST /api/salas`, `PUT /api/salas/{id}` | ADMIN | RF06, RF07 |
| `GET /api/salas/{id}/desativacao` (reservas que seriam canceladas) | ADMIN | RF08 |
| `POST /api/salas/{id}/desativar` e `/reativar` | ADMIN | RF08 |
| `GET /api/salas/disponibilidade` (`data`, `horaInicio`, `horaFim`; opcionais `tipoSalaId`, `capacidadeMinima`, `ignorarReservaId`) | PROFESSOR, ADMIN | RF10 |
| `GET /api/salas/{id}/agenda?data=` | PROFESSOR, ADMIN | RF18 |
| `GET /api/tipos-atividade` | autenticado | RF11 |
| `POST /api/reservas` | PROFESSOR | RF11–RF14 |
| `GET /api/reservas/{id}` | PROFESSOR, ADMIN | RF17, RF18 |
| `PUT /api/reservas/{id}` | PROFESSOR responsável | RF15 |
| `POST /api/reservas/{id}/cancelar` | PROFESSOR responsável, ADMIN | RF16 |
| `GET /api/reservas/minhas` (filtros `de`, `ate`, `status`, `salaId`) | PROFESSOR | RF17, RF34 |

No `PUT /api/salas/{id}`, no `PUT /api/usuarios/{id}` e no `PUT /api/reservas/{id}`, o campo opcional `atualizadoEm` (o valor lido na consulta) faz a API responder 409 se o registro tiver sido alterado nesse intervalo.

Regras de reservas (datas e horários no fuso America/Sao_Paulo):

- Não há sobreposição de sala nem de professor entre reservas confirmadas; encostar um horário no outro é permitido.
- Para criar uma reserva no mesmo dia, o início deve ser pelo menos 6 horas depois de agora. A antecedência não vale na alteração.
- Desativar uma sala, ou inativar ou mudar o perfil de um professor, cancela as reservas futuras correspondentes; a em andamento e as passadas permanecem.
- Uma reserva em andamento em sala desativada não pode ser alterada, somente cancelada (409).
- A capacidade de uma sala não pode ser reduzida abaixo do limite de uma reserva futura (409).

### Verificação

```sh
cd backend && dotnet build && dotnet test   # os testes de integração exigem o PostgreSQL na porta 5432
cd frontend && npm run build
```

Para criar novas migrations: `cd backend && dotnet tool restore && dotnet ef migrations add <Nome> --project Uam.Api -o Data/Migrations`.
