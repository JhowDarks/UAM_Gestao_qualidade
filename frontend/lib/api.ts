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
  return (texto ? JSON.parse(texto) : undefined) as T;
}

export const mensagemDe = (erro: unknown) =>
  erro instanceof ApiError ? erro.message : "Não foi possível contatar o servidor.";
