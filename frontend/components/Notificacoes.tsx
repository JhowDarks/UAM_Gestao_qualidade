"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { Carregando } from "@/components/Estados";
import { useSessao } from "@/components/Sessao";
import { api, mensagemDe, type Notificacao, type PaginaNotificacoes, type Perfil } from "@/lib/api";
import { instanteBr } from "@/lib/datas";

const INTERVALO_MS = 30_000;
/** Disparado em window quando uma tela altera notificações: o sino recontar. */
export const NOTIFICACOES_ALTERADAS = "uam:notificacoes-alteradas";
export const avisarAlteracao = () => window.dispatchEvent(new Event(NOTIFICACOES_ALTERADAS));

/** Aluno -> minhas inscrições; professor dono -> a reserva dele. Sem destino conhecido: sem link. */
export function destinoDe(n: Notificacao, perfil: Perfil | undefined): { href: string; texto: string } | null {
  if (n.inscricaoId !== null && (perfil === "ALUNO" || perfil === "PROFESSOR")) return { href: "/inscricoes", texto: "Ver minhas inscrições" };
  if (n.reservaId !== null && perfil === "PROFESSOR") return { href: "/reservas", texto: "Ver minhas reservas" };
  return null;
}

const plural = (n: number) => (n === 1 ? "1 notificação não lida" : `${n} notificações não lidas`);

/** Sino do cabeçalho: contador com consulta a cada 30 s (só com a aba visível) e painel das últimas. */
export function Sino() {
  const { usuario } = useSessao();
  const id = usuario?.id;
  const [naoLidas, setNaoLidas] = useState<number | null>(null);
  const [anuncio, setAnuncio] = useState("");
  const [aberto, setAberto] = useState(false);
  const raiz = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const anterior = useRef<number | null>(null);
  const ultimaContagem = useRef(0);

  const contar = useCallback(async () => {
    ultimaContagem.current = Date.now();
    try {
      const { naoLidas: n } = await api<{ naoLidas: number }>("/notificacoes/contagem");
      setNaoLidas(n);
      // Anuncia só aumentos (nova notificação), nunca a primeira leitura nem as leituras repetidas.
      if (anterior.current !== null && n > anterior.current) setAnuncio(plural(n));
      anterior.current = n;
    } catch {
      // Falha pontual de rede: mantém o último valor e tenta de novo no próximo ciclo.
    }
  }, []);

  useEffect(() => {
    if (id === undefined) return;
    anterior.current = null;
    let temporizador: ReturnType<typeof setInterval> | undefined;
    const parar = () => {
      clearInterval(temporizador);
      temporizador = undefined;
    };
    // focus e visibilitychange disparam juntos ao voltar à aba: uma consulta basta.
    const contarSeVelha = () => {
      if (Date.now() - ultimaContagem.current > 2000) contar();
    };
    const iniciar = () => {
      parar();
      contarSeVelha();
      temporizador = setInterval(contar, INTERVALO_MS);
    };
    const visibilidade = () => (document.visibilityState === "visible" ? iniciar() : parar());
    if (document.visibilityState === "visible") iniciar();
    document.addEventListener("visibilitychange", visibilidade);
    window.addEventListener("focus", contarSeVelha);
    window.addEventListener(NOTIFICACOES_ALTERADAS, contar);
    return () => {
      parar();
      document.removeEventListener("visibilitychange", visibilidade);
      window.removeEventListener("focus", contarSeVelha);
      window.removeEventListener(NOTIFICACOES_ALTERADAS, contar);
      setNaoLidas(null);
      setAnuncio("");
      setAberto(false);
    };
  }, [id, contar]);

  // Fecha com clique fora e devolve o foco ao sino com Esc.
  useEffect(() => {
    if (!aberto) return;
    const fora = (e: MouseEvent) => {
      if (raiz.current && !raiz.current.contains(e.target as Node)) {
        setAberto(false);
        // Clique em área sem foco deixaria o foco no body: devolve ao sino.
        setTimeout(() => {
          if (document.activeElement === document.body || document.activeElement === null) botao.current?.focus();
        }, 0);
      }
    };
    const tecla = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      setAberto(false);
      botao.current?.focus();
    };
    document.addEventListener("mousedown", fora);
    document.addEventListener("keydown", tecla);
    return () => {
      document.removeEventListener("mousedown", fora);
      document.removeEventListener("keydown", tecla);
    };
  }, [aberto]);

  if (!usuario) return null;
  const total = naoLidas ?? 0;

  return (
    <div className="sino" ref={raiz}>
      <button
        ref={botao}
        type="button"
        className="secundario sino-botao"
        aria-expanded={aberto}
        aria-controls={aberto ? "painel-notificacoes" : undefined}
        aria-label={naoLidas === null ? "Notificações" : `Notificações, ${plural(total)}`}
        onClick={() => setAberto((v) => !v)}
      >
        <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <path d="M6 8a6 6 0 1 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
          <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
        </svg>
        {total > 0 && <span className="contador" aria-hidden="true">{total > 99 ? "99+" : total}</span>}
      </button>
      <p className="so-leitor" role="status" aria-live="polite">{anuncio}</p>
      {aberto && (
        <PainelNotificacoes
          fechar={() => {
            setAberto(false);
            botao.current?.focus();
          }}
        />
      )}
    </div>
  );
}

function PainelNotificacoes({ fechar }: { fechar: () => void }) {
  const { usuario } = useSessao();
  const [itens, setItens] = useState<Notificacao[] | null>(null);
  const [erro, setErro] = useState("");
  const [erroAcao, setErroAcao] = useState("");
  const [versao, setVersao] = useState(0);
  const painel = useRef<HTMLElement>(null);
  const todas = useRef<HTMLButtonElement>(null);

  // Ao abrir, o foco entra no painel.
  useEffect(() => {
    painel.current?.focus();
  }, []);

  useEffect(() => {
    let atual = true;
    api<PaginaNotificacoes>("/notificacoes?pagina=1&tamanho=5").then(
      (p) => {
        if (!atual) return;
        setItens(p.itens);
        setErro("");
      },
      (e) => {
        if (!atual) return;
        setItens((antigos) => antigos ?? []);
        setErro(mensagemDe(e));
      },
    );
    return () => {
      atual = false;
    };
  }, [versao]);

  const temNaoLida = itens?.some((n) => !n.lida) ?? false;

  async function marcar(n: Notificacao) {
    setErroAcao("");
    try {
      const nova = await api<Notificacao>(`/notificacoes/${n.id}/lida`, { method: "POST" });
      setItens((atuais) => atuais?.map((x) => (x.id === n.id ? nova : x)) ?? null);
      avisarAlteracao();
      // O botão clicado some: o foco vai para "Marcar todas" (se ainda ativo) ou para o painel.
      requestAnimationFrame(() => {
        if (todas.current && !todas.current.disabled) todas.current.focus();
        else painel.current?.focus();
      });
    } catch (e) {
      setErroAcao(mensagemDe(e));
    }
  }

  async function marcarTodas() {
    setErroAcao("");
    try {
      await api("/notificacoes/lidas", { method: "POST" });
      setVersao((v) => v + 1);
      avisarAlteracao();
      requestAnimationFrame(() => painel.current?.focus());
    } catch (e) {
      setErroAcao(mensagemDe(e));
    }
  }

  return (
    <section id="painel-notificacoes" ref={painel} tabIndex={-1} className="painel-notificacoes" aria-label="Notificações recentes">
      <div className="titulo-painel">
        <h2>Notificações</h2>
        <button ref={todas} type="button" className="secundario" disabled={!temNaoLida} onClick={marcarTodas}>
          Marcar todas como lidas
        </button>
      </div>
      {erroAcao && <p className="erro" role="alert">{erroAcao}</p>}
      {itens === null ? (
        <Carregando />
      ) : erro ? (
        <div className="erro" role="alert">
          {erro}{" "}
          <button type="button" className="secundario" onClick={() => setVersao((v) => v + 1)}>
            Tentar novamente
          </button>
        </div>
      ) : itens.length === 0 ? (
        <p className="vazio">Você não tem notificações.</p>
      ) : (
        <ul className="lista-notificacoes">
          {itens.map((n) => (
            <ItemNotificacao key={n.id} n={n} perfil={usuario?.perfil} marcar={marcar} aoAbrir={fechar} />
          ))}
        </ul>
      )}
      <Link href="/notificacoes" className="ver-todas" onClick={fechar}>
        Ver todas as notificações
      </Link>
    </section>
  );
}

export function ItemNotificacao({
  n,
  perfil,
  marcar,
  aoAbrir,
}: {
  n: Notificacao;
  perfil: Perfil | undefined;
  marcar: (n: Notificacao) => void;
  aoAbrir?: () => void;
}) {
  const destino = destinoDe(n, perfil);
  return (
    <li className={n.lida ? "notificacao" : "notificacao nao-lida"}>
      <p className="quebra">
        {!n.lida && <span className="selo">Nova</span>} {n.mensagem}
      </p>
      <p className="dica">
        <time dateTime={n.enviadaEm}>{instanteBr(n.enviadaEm)}</time>
      </p>
      <div className="acoes">
        {destino && (
          <Link
            href={destino.href}
            onClick={() => {
              if (!n.lida) marcar(n);
              aoAbrir?.();
            }}
          >
            {destino.texto}
          </Link>
        )}
        {!n.lida && (
          <button type="button" className="secundario" onClick={() => marcar(n)} aria-label={`Marcar como lida: ${n.mensagem}`}>
            Marcar como lida
          </button>
        )}
      </div>
    </li>
  );
}
