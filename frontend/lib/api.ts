export type Perfil = "PENDENTE" | "ADMIN" | "PROFESSOR" | "ALUNO";
export type StatusUsuario = "ATIVO" | "INATIVO" | "EXCLUIDO";
export type StatusSolicitacao = "PENDENTE" | "APROVADA" | "REJEITADA";

export interface Usuario {
  id: number;
  nome: string;
  email: string;
  perfil: Perfil;
  status: StatusUsuario;
  criadoEm: string;
  atualizadoEm: string;
}

export interface Solicitacao {
  id: number;
  usuarioId: number;
  nome: string;
  email: string;
  perfilSolicitado: Perfil;
  status: StatusSolicitacao;
  justificativa: string | null;
  solicitadoEm: string;
  analisadoEm: string | null;
  analisadoPor: string | null;
}

export interface TipoSala {
  id: number;
  nome: string;
}

export interface Sala {
  id: number;
  nome: string;
  tipoSalaId: number;
  tipoSala: string;
  capacidade: number;
  localizacao: string;
  ativa: boolean;
  criadoEm: string;
  atualizadoEm: string;
}

export interface TipoAtividade {
  id: number;
  nome: string;
}

export interface Reserva {
  id: number;
  nome: string;
  descricao: string;
  tipoAtividadeId: number;
  tipoAtividade: string;
  salaId: number;
  sala: string;
  salaAtiva: boolean;
  professorId: number;
  professor: string;
  data: string; // yyyy-MM-dd
  horaInicio: string; // HH:mm
  horaFim: string;
  limiteParticipantes: number;
  /** Inscrições ATIVAS (professor e admin). */
  inscritos?: number;
  status: "CONFIRMADA" | "CANCELADA";
  /** Calculados pelo servidor (fuso America/Sao_Paulo). */
  iniciada: boolean;
  encerrada: boolean;
  criadoEm: string;
  atualizadoEm: string;
  canceladaEm: string | null;
}

export interface ReservaDisponivel {
  id: number;
  nome: string;
  descricao: string;
  tipoAtividadeId: number;
  tipoAtividade: string;
  salaId: number;
  sala: string;
  professorId: number;
  professor: string;
  data: string;
  horaInicio: string;
  horaFim: string;
  limiteParticipantes: number;
  inscritos: number;
  vagas: number;
  lotada: boolean;
  /** O usuário logado tem inscrição ATIVA. */
  inscrito: boolean;
  inscricaoId: number | null;
  /** O usuário logado é o professor da reserva. */
  responsavel: boolean;
}

export interface PaginaReservas {
  itens: ReservaDisponivel[];
  total: number;
  pagina: number;
  tamanho: number;
}

export interface ProfessorResumo {
  id: number;
  nome: string;
}

export interface Inscricao {
  id: number;
  reservaId: number;
  reservaNome: string;
  tipoAtividade: string;
  sala: string;
  professor: string;
  data: string;
  horaInicio: string;
  horaFim: string;
  reservaStatus: "CONFIRMADA" | "CANCELADA";
  status: "ATIVA" | "CANCELADA";
  inscritoEm: string;
  canceladaEm: string | null;
  podeCancelar: boolean;
  /** Hora local de São Paulo, sem fuso (yyyy-MM-ddTHH:mm:ss). */
  cancelavelAte: string;
}

export interface Participante {
  inscricaoId: number;
  usuarioId: number;
  nome: string;
  email: string;
  perfil: Perfil;
  inscritoEm: string;
}

export interface Participantes {
  reservaId: number;
  limiteParticipantes: number;
  total: number;
  vagas: number;
  participantes: Participante[];
}

export type TipoNotificacao = "CANCELAMENTO_RESERVA" | "CONFIRMACAO_INSCRICAO" | "LEMBRETE_24H" | "LEMBRETE_1H" | "ALTERACAO_RESERVA";

export interface Notificacao {
  id: number;
  tipo: TipoNotificacao;
  mensagem: string;
  enviadaEm: string; // UTC
  lida: boolean;
  lidaEm: string | null;
  reservaId: number | null;
  inscricaoId: number | null;
}

export interface PaginaNotificacoes {
  itens: Notificacao[];
  total: number;
  pagina: number;
  tamanho: number;
}

/** Contagens mostradas antes de desativar sala ou inativar/mudar o perfil de professor. */
export interface Desativacao {
  reservasFuturas: number;
  inscritosAtivos: number;
  professoresAvisados: number;
}

/** O que a exclusão de uma conta cancela (prévia) ou cancelou (resposta). */
export interface Exclusao {
  reservasCanceladas: number;
  inscritosAvisados: number;
  inscricoesCanceladas: number;
}

export interface PedidoSenha {
  id: number;
  usuarioId: number;
  nome: string;
  email: string;
  perfil: Perfil;
  status: StatusUsuario;
  solicitadoEm: string;
}

const CHAVE_TOKEN = "uam.token";

export const lerToken = () => localStorage.getItem(CHAVE_TOKEN);
export const salvarToken = (token: string) => localStorage.setItem(CHAVE_TOKEN, token);
export const apagarToken = () => localStorage.removeItem(CHAVE_TOKEN);

/** Disparado em window quando a API recusa o token da sessão (401). */
export const SESSAO_ENCERRADA = "uam:sessao-encerrada";

export class ApiError extends Error {
  constructor(public status: number, mensagem: string) {
    super(mensagem);
  }
}

export async function api<T>(caminho: string, opcoes: { method?: string; body?: unknown } = {}): Promise<T> {
  const token = lerToken();
  const resposta = await fetch(`/api${caminho}`, {
    method: opcoes.method ?? "GET",
    headers: {
      ...(opcoes.body !== undefined && { "Content-Type": "application/json" }),
      ...(token && { Authorization: `Bearer ${token}` }),
    },
    body: opcoes.body === undefined ? undefined : JSON.stringify(opcoes.body),
    cache: "no-store",
  });

  if (!resposta.ok) {
    // Só encerra se o token recusado ainda é o atual (ignora resposta atrasada de uma sessão anterior).
    // No login, 401 significa credenciais inválidas, não sessão expirada.
    if (resposta.status === 401 && caminho !== "/auth/login" && token && token === lerToken()) {
      apagarToken();
      window.dispatchEvent(new Event(SESSAO_ENCERRADA));
    }
    // Erros chegam como ProblemDetails; os de validação trazem "errors" por campo.
    const problema = await resposta.json().catch(() => null);
    const validacao = problema?.errors ? Object.values<string[]>(problema.errors).flat().join(" ") : null;
    // 5xx sem ProblemDetails vem do proxy do Next quando a API está fora do ar.
    const padrao =
      resposta.status >= 500 && !problema
        ? "Servidor indisponível. Tente novamente em instantes."
        : `Falha na requisição (${resposta.status}).`;
    throw new ApiError(resposta.status, validacao ?? problema?.detail ?? padrao);
  }

  const texto = await resposta.text();
  // A API devolve horas como HH:mm:ss; as telas e os campos usam HH:mm.
  const semSegundos = (chave: string, valor: unknown) =>
    (chave === "horaInicio" || chave === "horaFim") && typeof valor === "string" ? valor.slice(0, 5) : valor;
  return (texto ? JSON.parse(texto, semSegundos) : undefined) as T;
}

export const mensagemDe = (erro: unknown) =>
  erro instanceof ApiError ? erro.message : "Não foi possível contatar o servidor.";
