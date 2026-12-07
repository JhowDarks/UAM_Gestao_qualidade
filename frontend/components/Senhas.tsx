"use client";

import { useEffect, useId, useState } from "react";
import { Confirmacao } from "@/components/Confirmacao";
import { Carregando, Selo } from "@/components/Estados";
import { api, ApiError, mensagemDe, type PedidoSenha } from "@/lib/api";
import { instanteBr } from "@/lib/datas";

export interface Alvo {
  id: number;
  nome: string;
  /** id do botão que abriu o diálogo. */
  foco: string;
}

export function PedidosSenha({ versao, definir }: { versao: number; definir: (alvo: Alvo) => void }) {
  const [pedidos, setPedidos] = useState<PedidoSenha[] | null>(null);
  const [erro, setErro] = useState("");
  const [tentativa, setTentativa] = useState(0);

  useEffect(() => {
    let atual = true;
    api<PedidoSenha[]>("/usuarios/pedidos-senha").then(
      (lista) => {
        if (!atual) return;
        setPedidos(lista);
        setErro("");
      },
      (e) => atual && setErro(mensagemDe(e)),
    );
    return () => {
      atual = false;
    };
  }, [versao, tentativa]);

  return (
    <section className="secao" aria-labelledby="titulo-pedidos">
      <h2 id="titulo-pedidos" tabIndex={-1}>
        Pedidos de senha{pedidos && !erro ? ` (${pedidos.length})` : ""}
      </h2>
      <p className="aviso">
        Qualquer pessoa pode abrir um pedido informando um e-mail. Confirme a identidade de quem pediu antes de informar a nova senha.
      </p>
      {erro ? (
        <>
          <p className="erro" role="alert">{erro}</p>
          <button type="button" className="secundario" onClick={() => setTentativa((t) => t + 1)}>
            Tentar novamente
          </button>
        </>
      ) : pedidos === null ? (
        <Carregando />
      ) : pedidos.length === 0 ? (
        <p className="vazio">Nenhum pedido de senha pendente.</p>
      ) : (
        <div className="tabela">
          <table className="cartoes">
            <thead>
              <tr>
                <th>Nome</th>
                <th>E-mail</th>
                <th>Perfil</th>
                <th>Status</th>
                <th>Solicitado em</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {pedidos.map((p) => (
                <tr key={p.id}>
                  <td className="livre" data-rotulo="Nome">{p.nome}</td>
                  <td className="livre" data-rotulo="E-mail">{p.email}</td>
                  <td data-rotulo="Perfil">{p.perfil}</td>
                  <td data-rotulo="Status">
                    <Selo valor={p.status} />
                  </td>
                  <td data-rotulo="Solicitado em">{instanteBr(p.solicitadoEm)}</td>
                  <td>
                    <button
                      id={`senha-pedido-${p.id}`}
                      className="secundario"
                      aria-label={`Definir nova senha para ${p.nome}`}
                      onClick={() => definir({ id: p.usuarioId, nome: p.nome, foco: `senha-pedido-${p.id}` })}
                    >
                      Definir nova senha
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

export function DefinirSenha({
  alvo,
  fechar,
  salvo,
  desatualizado,
}: {
  alvo: Alvo;
  fechar: () => void;
  salvo: () => void;
  /** A API recusou porque a conta mudou: recarrega as listas. */
  desatualizado: () => void;
}) {
  const formulario = useId();
  const [erro, setErro] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando) return;
    const dados = new FormData(evento.currentTarget);
    const novaSenha = String(dados.get("novaSenha"));
    if (novaSenha !== dados.get("confirmacao")) {
      setErro("As senhas não conferem.");
      return;
    }
    setErro("");
    setEnviando(true);
    try {
      await api(`/usuarios/${alvo.id}/senha`, { method: "PUT", body: { novaSenha } });
      salvo();
    } catch (e) {
      setErro(mensagemDe(e));
      setEnviando(false);
      if (e instanceof ApiError && (e.status === 404 || e.status === 409)) desatualizado();
    }
  }

  return (
    <Confirmacao
      titulo={`Definir nova senha para ${alvo.nome}`}
      confirmar={enviando ? "Salvando…" : "Definir senha"}
      formulario={formulario}
      foco={alvo.foco}
      ocupado={enviando}
      erro={erro}
      cancelar={fechar}
      leve
    >
      <form id={formulario} className="coluna" onSubmit={enviar} onChange={() => setErro("")}>
        <p className="dica">A senha deve ter de 8 a 128 caracteres. Informe-a à pessoa por fora do sistema.</p>
        <label>
          Nova senha
          <input name="novaSenha" type="password" required minLength={8} maxLength={128} autoComplete="new-password" />
        </label>
        <label>
          Confirmar nova senha
          <input name="confirmacao" type="password" required minLength={8} maxLength={128} autoComplete="new-password" />
        </label>
        {erro && <p className="erro" role="alert">{erro}</p>}
      </form>
    </Confirmacao>
  );
}
