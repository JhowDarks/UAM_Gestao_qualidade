"use client";

import { useEffect, useRef, useState } from "react";
import { Carregando } from "@/components/Estados";
import { avisarAlteracao, ItemNotificacao } from "@/components/Notificacoes";
import { RequerLogin, useSessao } from "@/components/Sessao";
import { api, mensagemDe, type Notificacao, type PaginaNotificacoes } from "@/lib/api";

export default function Pagina() {
  return (
    <RequerLogin>
      <Notificacoes />
    </RequerLogin>
  );
}

const TAMANHO = 20;

function Notificacoes() {
  const perfil = useSessao().usuario?.perfil;
  const [somenteNaoLidas, setSomenteNaoLidas] = useState(false);
  const [pagina, setPagina] = useState(1);
  const [dados, setDados] = useState<PaginaNotificacoes | null>(null); // null: primeira carga
  const [erroLista, setErroLista] = useState("");
  const [erro, setErro] = useState("");
  const [sucesso, setSucesso] = useState("");
  const [versao, setVersao] = useState(0);
  const [marcando, setMarcando] = useState(false);
  const titulo = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    let atual = true;
    api<PaginaNotificacoes>(`/notificacoes?somenteNaoLidas=${somenteNaoLidas}&pagina=${pagina}&tamanho=${TAMANHO}`).then(
      (p) => {
        if (!atual) return;
        const ultima = Math.max(1, Math.ceil(p.total / p.tamanho));
        // Marcar como lidas no filtro "não lidas" pode esvaziar a última página.
        if (p.itens.length === 0 && pagina > ultima) {
          setPagina(ultima);
          return;
        }
        setDados(p);
        setErroLista("");
      },
      (e) => {
        if (!atual) return;
        setErroLista(mensagemDe(e));
        setDados((antigos) => antigos ?? { itens: [], total: 0, pagina, tamanho: TAMANHO });
      },
    );
    return () => {
      atual = false;
    };
  }, [somenteNaoLidas, pagina, versao]);

  async function marcar(n: Notificacao) {
    setErro("");
    setSucesso("");
    try {
      await api(`/notificacoes/${n.id}/lida`, { method: "POST" });
      setVersao((v) => v + 1);
      avisarAlteracao();
    } catch (e) {
      setErro(mensagemDe(e));
    }
  }

  async function marcarTodas() {
    setErro("");
    setSucesso("");
    setMarcando(true);
    try {
      const { marcadas } = await api<{ marcadas: number }>("/notificacoes/lidas", { method: "POST" });
      setSucesso(marcadas === 0 ? "Não havia notificações não lidas." : marcadas === 1 ? "1 notificação marcada como lida." : `${marcadas} notificações marcadas como lidas.`);
      setVersao((v) => v + 1);
      avisarAlteracao();
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setMarcando(false);
  }

  function irParaPagina(nova: number) {
    setPagina(nova);
    titulo.current?.focus();
  }

  const totalPaginas = dados ? Math.max(1, Math.ceil(dados.total / dados.tamanho)) : 1;

  return (
    <>
      <div className="titulo">
        <h1 ref={titulo} tabIndex={-1}>
          Notificações
        </h1>
        <button type="button" className="secundario" disabled={marcando} onClick={marcarTodas}>
          {marcando ? "Marcando…" : "Marcar todas como lidas"}
        </button>
      </div>

      <section className="painel" aria-label="Filtro das notificações">
        <label className="opcao">
          <input
            type="checkbox"
            checked={somenteNaoLidas}
            onChange={(e) => {
              setSomenteNaoLidas(e.target.checked);
              setPagina(1);
            }}
          />
          Somente não lidas
        </label>
      </section>

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}
      {erroLista && (
        <div className="erro" role="alert">
          {erroLista}{" "}
          <button type="button" className="secundario" onClick={() => setVersao((v) => v + 1)}>
            Tentar novamente
          </button>
        </div>
      )}

      {dados === null ? (
        <Carregando />
      ) : dados.itens.length > 0 ? (
        <>
          <p className="contagem" role="status">
            {dados.total === 1 ? "1 notificação" : `${dados.total} notificações`}
            {somenteNaoLidas ? " não lidas" : ""}
          </p>
          <ul className="lista-notificacoes painel">
            {dados.itens.map((n) => (
              <ItemNotificacao key={n.id} n={n} perfil={perfil} marcar={marcar} />
            ))}
          </ul>
          {totalPaginas > 1 && (
            <nav className="paginacao" aria-label="Paginação das notificações">
              <button type="button" className="secundario" disabled={pagina <= 1} onClick={() => irParaPagina(pagina - 1)}>
                Anterior
              </button>
              <span>
                Página {dados.pagina} de {totalPaginas}
              </span>
              <button type="button" className="secundario" disabled={pagina >= totalPaginas} onClick={() => irParaPagina(pagina + 1)}>
                Próxima
              </button>
            </nav>
          )}
        </>
      ) : (
        !erroLista && <p className="vazio">{somenteNaoLidas ? "Você não tem notificações não lidas." : "Você ainda não tem notificações."}</p>
      )}
    </>
  );
}
