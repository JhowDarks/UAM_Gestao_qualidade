# Modelo Entidade-Relacionamento — Sistema de Reservas de Salas

## 1. Diagrama

```mermaid
erDiagram
    USUARIO ||--o{ SOLICITACAO_PERFIL : "faz"
    USUARIO |o--o{ SOLICITACAO_PERFIL : "analisa (admin)"
    USUARIO ||--o{ PEDIDO_RECUPERACAO_SENHA : "solicita"
    USUARIO |o--o{ PEDIDO_RECUPERACAO_SENHA : "atende (admin)"
    USUARIO ||--o{ RESERVA : "é responsável (professor)"
    USUARIO ||--o{ INSCRICAO : "realiza"
    USUARIO ||--o{ NOTIFICACAO : "recebe"

    TIPO_SALA ||--o{ SALA : "classifica"
    TIPO_ATIVIDADE ||--o{ RESERVA : "classifica"
    SALA ||--o{ RESERVA : "é ocupada por"
    RESERVA ||--o{ INSCRICAO : "possui"
    RESERVA |o--o{ NOTIFICACAO : "origina"
    INSCRICAO |o--o{ NOTIFICACAO : "origina"

    USUARIO {
        int id PK
        string nome
        string email UK
        string senha_hash
        enum perfil "ADMIN | PROFESSOR | ALUNO | PENDENTE"
        enum status "ATIVO | INATIVO | EXCLUIDO"
        datetime criado_em
        datetime atualizado_em
        datetime excluido_em "nullable (exclusão lógica)"
    }

    SOLICITACAO_PERFIL {
        int id PK
        int usuario_id FK
        int analisado_por FK "nullable, admin"
        enum perfil_solicitado "ALUNO | PROFESSOR"
        enum status "PENDENTE | APROVADA | REJEITADA"
        string justificativa "nullable"
        datetime solicitado_em
        datetime analisado_em "nullable"
    }

    PEDIDO_RECUPERACAO_SENHA {
        int id PK
        int usuario_id FK
        int atendido_por_id FK "nullable, admin"
        datetime solicitado_em
        datetime atendido_em "nullable"
    }

    TIPO_SALA {
        int id PK
        string nome UK "ex: laboratório, auditório"
    }

    SALA {
        int id PK
        int tipo_sala_id FK
        string nome UK
        int capacidade
        string localizacao
        boolean ativa
        datetime criado_em
        datetime atualizado_em
    }

    TIPO_ATIVIDADE {
        int id PK
        string nome UK "ex: aula, workshop, monitoria"
    }

    RESERVA {
        int id PK
        int sala_id FK
        int professor_id FK
        int tipo_atividade_id FK
        string nome
        string descricao
        date data
        time hora_inicio
        time hora_fim
        int limite_participantes
        enum status "CONFIRMADA | CANCELADA"
        datetime criado_em
        datetime atualizado_em
        datetime cancelada_em "nullable"
    }

    INSCRICAO {
        int id PK
        int reserva_id FK
        int usuario_id FK
        enum status "ATIVA | CANCELADA"
        datetime inscrito_em
        datetime cancelada_em "nullable"
    }

    NOTIFICACAO {
        int id PK
        int usuario_id FK
        int reserva_id FK "nullable"
        int inscricao_id FK "nullable"
        enum tipo "CANCELAMENTO_RESERVA | CONFIRMACAO_INSCRICAO | LEMBRETE_24H | LEMBRETE_1H"
        string mensagem
        datetime agendada_para
        datetime enviada_em "nullable"
        boolean lida
    }
```

## 2. Descrição das entidades

| Entidade | Descrição | Requisitos |
|---|---|---|
| USUARIO | Conta de acesso. O campo `perfil` inicia como `PENDENTE` e só muda após aprovação. Exclusão lógica preserva histórico de reservas e inscrições. | RF01, RF03, RF04, RF05, RF27, RF28 |
| SOLICITACAO_PERFIL | Pedido de perfil (aluno/professor) feito no cadastro, com decisão do administrador. Mantém o histórico de aprovações. | RF01, RF02 |
| PEDIDO_RECUPERACAO_SENHA | Pedido de nova senha registrado por conta ativa, atendido por um administrador (no máximo 1 pendente por usuário). | RF26 |
| TIPO_SALA | Domínio de tipos de sala. | RF06, RF32 |
| SALA | Espaço físico reservável. `ativa = false` bloqueia novas reservas. | RF06–RF10, RF18, RF32 |
| TIPO_ATIVIDADE | Domínio de tipos de atividade, usado no filtro de reservas. | RF11, RF33 |
| RESERVA | Uso de uma sala em data e horário, sob responsabilidade de um professor. | RF11–RF18, RF34 |
| INSCRICAO | Vínculo de aluno ou professor com uma reserva (N:N entre USUARIO e RESERVA). | RF19–RF25, RF30 |
| NOTIFICACAO | Mensagens de cancelamento, confirmação e lembretes (24h e 1h). | RF29, RF30, RF31 |

## 3. Cardinalidades

- Usuário 1:N Solicitação de perfil. Um admin analisa 0..N solicitações.
- Usuário 1:N Pedido de recuperação de senha. Um admin atende 0..N pedidos.
- Tipo de sala 1:N Sala.
- Tipo de atividade 1:N Reserva.
- Sala 1:N Reserva.
- Professor (usuário) 1:N Reserva.
- Reserva N:N Usuário, resolvido pela entidade associativa Inscrição.
- Usuário 1:N Notificação. Reserva e Inscrição 0..N Notificação.

## 4. Regras de integridade

Regras que o esquema sozinho não garante e que devem ser tratadas na aplicação ou no banco (constraints, triggers):

| Regra | Requisito | Implementação sugerida |
|---|---|---|
| E-mail único | RF01 | `UNIQUE(email)` |
| `hora_fim > hora_inicio`; `data` futura na criação | RF11, RF12 | `CHECK` e validação na aplicação |
| Sem conflito de sala: duas reservas `CONFIRMADA` na mesma sala não podem se sobrepor | RF13 | Exclusion constraint (PostgreSQL) em `(sala_id, data, intervalo de tempo)` ou verificação transacional |
| Sem conflito do professor responsável | RF14 | Idem, por `professor_id` |
| Reserva só em sala `ativa` | RF08 | Validação na aplicação |
| Só usuários com perfil `PROFESSOR` criam reservas | RF05, RF11 | Validação de perfil |
| Inscrições `ATIVA` ≤ `limite_participantes` | RF21 | Contagem dentro de transação, com lock na reserva |
| `limite_participantes` ≤ `capacidade` da sala | RF11 | Validação na aplicação (sugerida, não explícita nos requisitos) |
| Uma inscrição ativa por usuário e reserva | RF20 | `UNIQUE(reserva_id, usuario_id)` parcial onde `status = 'ATIVA'` |
| Sem conflito de horário entre inscrições do mesmo usuário | RF22 | Consulta por sobreposição de data e horário nas inscrições ativas (inclui reservas das quais é professor) |
| Cancelamento de inscrição até 2h antes do início | RF23 | Validação: `agora <= data + hora_inicio - 2h` |
| Cancelar reserva cancela suas inscrições e gera notificações | RF16, RF29 | Transação na aplicação |
| Lembretes agendados na inscrição (24h e 1h antes) e removidos no cancelamento | RF31 | Criar 2 `NOTIFICACAO` com `agendada_para`; job periódico envia as pendentes |

## 5. Decisões de modelagem

1. **Perfil como enum em USUARIO**: cada usuário tem um único perfil ativo, o que atende os requisitos. Uma tabela de papéis só se justifica se um usuário puder acumular perfis.
2. **SOLICITACAO_PERFIL separada**: RF02 exige aprovar ou rejeitar, e isso é um evento com autor, data e resultado. Guardar só um flag em USUARIO perderia esse histórico.
3. **Exclusão lógica de usuário e cancelamento por status**: reservas e inscrições canceladas continuam consultáveis (RF34 filtra por status). Na exclusão (RF27/RF28), aplica-se apenas a marcação lógica (`status = EXCLUIDO` e `excluido_em`), sem anonimizar nem apagar dados (nome, e-mail e `senha_hash` permanecem no registro, mantendo o e-mail ocupado e o histórico preservado), cancelando em cascata as reservas e inscrições futuras do usuário.
4. **Data e horário em RESERVA** (`data`, `hora_inicio`, `hora_fim`): os requisitos falam em "data e horário" sem definir períodos fixos. Se a instituição usar turnos ou slots padronizados, crie a entidade `PERIODO` e substitua `hora_inicio`/`hora_fim` por `periodo_id`.
5. **TIPO_SALA e TIPO_ATIVIDADE como tabelas de domínio**: permitem que o admin adicione tipos sem alterar o código. Os requisitos não definem se esses tipos são fixos. Se forem, troque por enums.
6. **Conflito de horário do usuário (RF22)** deve considerar também as reservas em que o professor é responsável, não só as inscrições.
