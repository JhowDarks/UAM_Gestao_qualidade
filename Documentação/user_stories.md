# Histórias de Usuário — Sistema de Reservas de Salas

## 1. Cadastro e Autenticação

### RF01 — Cadastro de Usuário

**Como** usuário  
**Eu quero** realizar meu cadastro informando meus dados e o perfil desejado  
**Para que** eu possa solicitar acesso ao sistema como aluno ou professor

### RF02 — Aprovação de Perfil

**Como** administrador  
**Eu quero** analisar e aprovar ou rejeitar o perfil solicitado por um usuário  
**Para que** eu possa controlar quais usuários terão acesso às funcionalidades de aluno ou professor

### RF03 — Autenticação

**Como** usuário  
**Eu quero** realizar login no sistema  
**Para que** eu possa acessar as funcionalidades disponíveis para o meu perfil

### RF04 — Gerenciamento de Usuários

**Como** administrador  
**Eu quero** consultar e gerenciar os usuários cadastrados  
**Para que** eu possa manter o controle sobre as contas e seus respectivos perfis

### RF05 — Controle de Acesso

**Como** administrador  
**Eu quero** que o sistema controle o acesso às funcionalidades de acordo com o perfil do usuário  
**Para que** cada usuário possa executar somente as ações permitidas para sua função

### RF26 — Recuperar Senha

**Como** usuário  
**Eu quero** solicitar a recuperação de minha senha informando meu email  
**Para que** o administrador possa redefinir minha senha caso eu a esqueça

### RF27 — Deletar Conta de Usuário

**Como** usuário  
**Eu quero** solicitar a exclusão de minha conta do sistema  
**Para que** eu possa encerrar meu acesso quando não precisar mais utilizar o sistema

### RF28 — Deletar Usuário (Admin)

**Como** administrador  
**Eu quero** deletar uma conta de usuário do sistema  
**Para que** eu possa encerrar o acesso de usuários inativos ou que violaram as políticas

---

## 2. Gerenciamento de Salas

### RF06 — Cadastro de Sala

**Como** administrador  
**Eu quero** cadastrar salas informando nome, tipo, capacidade e localização  
**Para que** as salas disponíveis na instituição possam ser utilizadas no sistema de reservas

### RF07 — Alteração de Sala

**Como** administrador  
**Eu quero** alterar os dados de uma sala  
**Para que** as informações cadastradas permaneçam atualizadas

### RF08 — Desativação de Sala

**Como** administrador  
**Eu quero** desativar uma sala  
**Para que** ela não possa receber novas reservas enquanto estiver indisponível para utilização

### RF09 — Consulta de Salas

**Como** usuário  
**Eu quero** consultar as salas cadastradas e suas características  
**Para que** eu possa identificar os espaços disponíveis na instituição

### RF10 — Consulta de Disponibilidade

**Como** professor  
**Eu quero** consultar a disponibilidade das salas em uma determinada data e período  
**Para que** eu possa escolher uma sala adequada para minha reserva

---

## 3. Gerenciamento de Reservas

### RF11 — Criar Reserva

**Como** professor  
**Eu quero** criar uma reserva informando nome, descrição, sala, data, horário e limite de participantes  
**Para que** eu possa reservar um espaço da instituição para uma atividade

### RF12 — Reserva para Data Futura

**Como** professor  
**Eu quero** criar reservas para qualquer data futura  
**Para que** eu possa planejar atividades com antecedência sem um limite máximo de dias

### RF13 — Impedir Conflito de Sala

**Como** professor  
**Eu quero** que o sistema verifique conflitos de horário da sala durante a criação da reserva  
**Para que** duas reservas não ocupem a mesma sala simultaneamente

### RF14 — Impedir Conflito do Professor Responsável

**Como** professor  
**Eu quero** que o sistema verifique meus horários durante a criação de uma reserva  
**Para que** eu não seja responsável por duas reservas simultaneamente

### RF15 — Alterar Reserva

**Como** professor  
**Eu quero** alterar uma reserva de minha responsabilidade  
**Para que** eu possa corrigir ou atualizar suas informações quando necessário

### RF16 — Cancelar Reserva

**Como** professor  
**Eu quero** cancelar uma reserva de minha responsabilidade  
**Para que** a sala possa voltar a ficar disponível para outras atividades

### RF17 — Consultar Minhas Reservas

**Como** professor  
**Eu quero** consultar as reservas que criei  
**Para que** eu possa acompanhar minhas atividades agendadas

### RF18 — Consultar Agenda da Sala

**Como** professor  
**Eu quero** consultar a agenda de uma sala em determinada data  
**Para que** eu possa visualizar os horários ocupados e disponíveis

---

## 4. Inscrições

### RF19 — Consultar Reservas Disponíveis

**Como** aluno ou professor  
**Eu quero** consultar as reservas disponíveis para inscrição  
**Para que** eu possa encontrar atividades das quais desejo participar

### RF20 — Inscrever-se em Reserva

**Como** aluno ou professor  
**Eu quero** me inscrever em uma reserva disponível  
**Para que** eu possa participar da atividade programada

### RF21 — Impedir Inscrição em Reserva Lotada

**Como** aluno ou professor  
**Eu quero** que o sistema verifique a quantidade de vagas antes da inscrição  
**Para que** o limite de participantes da reserva não seja ultrapassado

### RF22 — Impedir Conflito de Inscrição

**Como** aluno ou professor  
**Eu quero** que o sistema verifique meus compromissos antes de realizar uma inscrição  
**Para que** eu não possa participar de duas reservas com horários conflitantes

### RF23 — Cancelar Inscrição

**Como** aluno ou professor  
**Eu quero** cancelar minha inscrição até duas horas antes do início da reserva  
**Para que** eu possa liberar minha vaga quando não puder mais participar da atividade

### RF24 — Consultar Minhas Inscrições

**Como** aluno ou professor  
**Eu quero** consultar as reservas nas quais estou inscrito  
**Para que** eu possa acompanhar minhas atividades programadas

### RF25 — Consultar Participantes

**Como** professor  
**Eu quero** consultar os participantes inscritos em uma reserva de minha responsabilidade  
**Para que** eu possa saber quais usuários participarão da atividade

---

## 5. Notificações e Comunicação

### RF29 — Notificar Cancelamento de Reserva

**Como** sistema  
**Eu quero** notificar todos os participantes inscritos quando uma reserva é cancelada  
**Para que** eles saibam que a atividade não acontecerá e possam planejar suas agendas

### RF30 — Confirmação de Inscrição

**Como** aluno ou professor  
**Eu quero** receber uma confirmação quando minha inscrição em uma reserva é efetuada com sucesso  
**Para que** eu tenha certeza de que fui inscrito na atividade

### RF31 — Lembretes de Atividade

**Como** aluno ou professor  
**Eu quero** receber lembretes sobre as atividades nas quais estou inscrito (24h, 1h antes)  
**Para que** eu não esqueça de participar das atividades programadas

---

## 6. Busca e Filtros

### RF32 — Buscar Salas por Critérios

**Como** usuário  
**Eu quero** buscar salas por nome, tipo e capacidade  
**Para que** eu possa encontrar facilmente a sala que atende às minhas necessidades

### RF33 — Filtrar Reservas Disponíveis

**Como** aluno ou professor  
**Eu quero** filtrar as reservas disponíveis por período, tipo de atividade e professor responsável  
**Para que** eu possa encontrar mais rapidamente as atividades de interesse

### RF34 — Filtrar Minhas Reservas

**Como** professor  
**Eu quero** filtrar minhas reservas por período, status (confirmada, cancelada) e sala  
**Para que** eu possa visualizar mais facilmente minhas atividades agendadas