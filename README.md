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

## Documentação

- [Histórias de usuário](Documentação/user_stories.md): os 34 requisitos funcionais (RF01 a RF34).
- [Modelo entidade-relacionamento](Documentação/modelo_er.md): diagrama, entidades, cardinalidades e regras de integridade.
