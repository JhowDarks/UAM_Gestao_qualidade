"use client";

import { useEffect, useState } from "react";
import { SomenteAdmin } from "@/components/Sessao";
import { api, mensagemDe, type Solicitacao } from "@/lib/api";

export default function Pagina() {
  return (
    <SomenteAdmin>
      <Solicitacoes />
    </SomenteAdmin>
  );
}

function Solicitacoes() {
  const [status, setStatus] = useState("PENDENTE");
  const [lista, setLista] = useState<Solicitacao[]>([]);
  const [justificativas, setJustificativas] = useState<Record<number, string>>({});
  const [erro, setErro] = useState(""); // falha ao aprovar/rejeitar
  const [erroLista, setErroLista] = useState("");
  const [versao, setVersao] = useState(0); // incrementar recarrega a lista com o filtro atual

  useEffect(() => {
    let atual = true; // false quando o filtro muda: a resposta antiga é descartada
    api<Solicitacao[]>(`/solicitacoes${status && `?status=${status}`}`).then(
      (solicitacoes) => {
        if (!atual) return;
        setLista(solicitacoes);
        setErroLista("");
      },
      (e) => {
        if (!atual) return;
        setLista([]);
        setErroLista(mensagemDe(e));
      },
    );
    return () => {
      atual = false;
    };
  }, [status, versao]);

  async function analisar(id: number, acao: "aprovar" | "rejeitar") {
    setErro("");
    try {
      await api(`/solicitacoes/${id}/${acao}`, { method: "POST", body: { justificativa: justificativas[id] ?? null } });
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setVersao((v) => v + 1);
  }

  return (
    <>
      <h1>Solicitações de perfil</h1>
      <div className="filtros">
        <select
          aria-label="Status"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value);
            setErro("");
          }}
        >
          <option value="PENDENTE">Pendentes</option>
          <option value="APROVADA">Aprovadas</option>
          <option value="REJEITADA">Rejeitadas</option>
          <option value="">Todas</option>
        </select>
      </div>
      {erro && <p className="erro" role="alert">{erro}</p>}
      {erroLista && <p className="erro" role="alert">{erroLista}</p>}
      <div className="tabela">
        <table className="cartoes">
          <thead>
            <tr>
              <th>Nome</th>
              <th>E-mail</th>
              <th>Perfil</th>
              <th>Solicitado em</th>
              <th>Situação</th>
              <th>Justificativa (opcional)</th>
            </tr>
          </thead>
          <tbody>
            {lista.map((s) => (
              <tr key={s.id}>
                <td data-rotulo="Nome">{s.nome}</td>
                <td data-rotulo="E-mail">{s.email}</td>
                <td data-rotulo="Perfil">{s.perfilSolicitado}</td>
                <td data-rotulo="Solicitado em">{new Date(s.solicitadoEm).toLocaleString("pt-BR")}</td>
                <td data-rotulo="Situação">
                  {s.status}
                  {s.analisadoPor && ` por ${s.analisadoPor}`}
                </td>
                <td data-rotulo="Justificativa">
                  {s.status === "PENDENTE" ? (
                    <>
                      <input
                        aria-label={`Justificativa para ${s.nome}`}
                        maxLength={500}
                        value={justificativas[s.id] ?? ""}
                        onChange={(e) => setJustificativas({ ...justificativas, [s.id]: e.target.value })}
                      />{" "}
                      <button onClick={() => analisar(s.id, "aprovar")}>Aprovar</button>
                      <button onClick={() => analisar(s.id, "rejeitar")}>Rejeitar</button>
                    </>
                  ) : (
                    s.justificativa ?? "—"
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!erroLista && lista.length === 0 && <p>Nenhuma solicitação.</p>}
    </>
  );
}
