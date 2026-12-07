"use client";

import { useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { Carregando } from "@/components/Estados";
import { FormularioReserva, type Preenchimento } from "@/components/FormularioReserva";
import { focoEditarReserva, TabelaReservas } from "@/components/Reservas";
import { RequerPerfil } from "@/components/Sessao";
import { api, mensagemDe, type Reserva, type Sala, type TipoAtividade } from "@/lib/api";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["PROFESSOR"]}>
      <Suspense fallback={<Carregando />}>
        <MinhasReservas />
      </Suspense>
    </RequerPerfil>
  );
}

const SEM_FILTRO = { de: "", ate: "", status: "", salaId: "" };
const FOCO_NOVA = "nova-reserva";

function MinhasReservas() {
  const parametros = useSearchParams();
  // Vindo da tela de disponibilidade: o formulário abre preenchido.
  const [inicial, setInicial] = useState<Preenchimento>(() => Object.fromEntries(parametros));
  const [edicao, setEdicao] = useState<Reserva | "nova" | null>(parametros.has("salaId") ? "nova" : null);
  const [filtro, setFiltro] = useState(SEM_FILTRO);
  // Opções do filtro: inclui salas desativadas em que o professor tem reservas.
  const [salasFiltro, setSalasFiltro] = useState<{ id: number; nome: string }[]>([]);
  const [lista, setLista] = useState<Reserva[] | null>(null); // null: primeira carga
  const [salas, setSalas] = useState<Sala[] | null>(null);
  const [tipos, setTipos] = useState<TipoAtividade[]>([]);
  const [erro, setErro] = useState("");
  const [erroLista, setErroLista] = useState("");
  const [erroApoio, setErroApoio] = useState("");
  const [sucesso, setSucesso] = useState("");
  const [aviso, setAviso] = useState("");
  const [versao, setVersao] = useState(0);
  const periodoInvalido = Boolean(filtro.de && filtro.ate && filtro.ate < filtro.de);
  const filtrando = Object.values(filtro).some(Boolean);

  // Os parâmetros da disponibilidade já foram lidos: recarregar a página não deve reabrir o formulário.
  useEffect(() => {
    if (window.location.search) window.history.replaceState(null, "", window.location.pathname);
  }, []);

  useEffect(() => {
    Promise.all([api<Sala[]>("/salas"), api<TipoAtividade[]>("/tipos-atividade"), api<Reserva[]>("/reservas/minhas")]).then(
      ([s, t, todas]) => {
        // A API só lista salas ativas para o professor; as demais vêm das próprias reservas.
        const opcoes = new Map(todas.map((r) => [r.salaId, r.salaAtiva ? r.sala : `${r.sala} (desativada)`]));
        s.forEach((sala) => opcoes.set(sala.id, sala.nome));
        setSalasFiltro([...opcoes].map(([id, nome]) => ({ id, nome })).sort((a, b) => a.nome.localeCompare(b.nome, "pt-BR")));
        setSalas(s);
        setTipos(t);
        setErroApoio("");
      },
      (e) => setErroApoio(mensagemDe(e)),
    );
  }, [versao]);

  useEffect(() => {
    if (periodoInvalido) return;
    let atual = true;
    const query = new URLSearchParams(Object.entries(filtro).filter(([, valor]) => valor));
    api<Reserva[]>(`/reservas/minhas?${query}`).then(
      (reservas) => {
        if (!atual) return;
        setLista(reservas);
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
  }, [filtro, versao, periodoInvalido]);

  const recarregar = () => setVersao((v) => v + 1);
  const limparMensagens = () => {
    setSucesso("");
    setErro("");
    setAviso("");
  };

  function filtrar(novo: typeof SEM_FILTRO) {
    limparMensagens();
    setFiltro(novo);
  }

  function abrir(alvo: Reserva | "nova") {
    limparMensagens();
    setInicial({});
    setEdicao(alvo);
  }

  const focar = (id: string) => (document.getElementById(id) ?? document.getElementById("titulo-reservas"))?.focus();

  return (
    <>
      <div className="titulo">
        <h1 id="titulo-reservas" tabIndex={-1}>
          Minhas reservas
        </h1>
        <button id={FOCO_NOVA} type="button" onClick={() => abrir("nova")}>
          Nova reserva
        </button>
      </div>

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}
      {erroApoio && (
        <div className="erro" role="alert">
          Não foi possível carregar salas e tipos de atividade. {erroApoio}{" "}
          <button type="button" className="secundario" onClick={recarregar}>
            Tentar novamente
          </button>
        </div>
      )}

      {edicao && salas && (
        <FormularioReserva
          key={edicao === "nova" ? "nova" : `${edicao.id}-${edicao.atualizadoEm}`}
          reserva={edicao === "nova" ? null : edicao}
          inicial={inicial}
          salas={salas.filter((s) => s.ativa)}
          tipos={tipos}
          aviso={aviso}
          fechar={() => {
            setEdicao(null);
            focar(edicao === "nova" ? FOCO_NOVA : focoEditarReserva(edicao.id));
          }}
          salvo={(mensagem) => {
            limparMensagens();
            setSucesso(mensagem);
            setEdicao(null);
            focar("titulo-reservas");
            recarregar();
          }}
          desatualizada={(nova) => {
            recarregar();
            if (nova.status !== "CONFIRMADA" || nova.encerrada) {
              setEdicao(null);
              setErro("A reserva foi cancelada ou encerrada e não pode mais ser alterada.");
              return;
            }
            setAviso("A reserva foi alterada. Os dados foram recarregados e o que você digitou foi descartado. Revise e salve novamente.");
            setEdicao(nova);
          }}
        />
      )}

      <section className="painel" aria-label="Filtros das reservas">
        <div className="filtros">
          <label>
            De
            <input type="date" value={filtro.de} onChange={(e) => filtrar({ ...filtro, de: e.target.value })} />
          </label>
          <label>
            Até
            <input type="date" aria-invalid={periodoInvalido} value={filtro.ate} onChange={(e) => filtrar({ ...filtro, ate: e.target.value })} />
          </label>
          <label>
            Situação
            <select value={filtro.status} onChange={(e) => filtrar({ ...filtro, status: e.target.value })}>
              <option value="">Todas</option>
              <option value="CONFIRMADA">Confirmadas</option>
              <option value="CANCELADA">Canceladas</option>
            </select>
          </label>
          <label>
            Sala
            <select value={filtro.salaId} onChange={(e) => filtrar({ ...filtro, salaId: e.target.value })}>
              <option value="">Todas as salas</option>
              {salasFiltro.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.nome}
                </option>
              ))}
            </select>
          </label>
          {filtrando && (
            <button type="button" className="secundario" onClick={() => filtrar(SEM_FILTRO)}>
              Limpar filtros
            </button>
          )}
        </div>
        {periodoInvalido && (
          <p className="aviso aviso-campo" role="alert">
            A data final é anterior à inicial. O período não foi aplicado.
          </p>
        )}
      </section>

      {erroLista && (
        <div className="erro" role="alert">
          {erroLista}{" "}
          <button type="button" className="secundario" onClick={recarregar}>
            Tentar novamente
          </button>
        </div>
      )}
      {lista === null ? (
        <Carregando />
      ) : lista.length > 0 ? (
        <TabelaReservas
          reservas={lista}
          editar={abrir}
          cancelada={(r, falha) => {
            limparMensagens();
            if (falha) setErro(falha);
            else {
              setSucesso(`Reserva “${r.nome}” cancelada.`);
              setEdicao((atual) => (atual !== "nova" && atual?.id === r.id ? null : atual));
            }
            focar("titulo-reservas");
            recarregar();
          }}
        />
      ) : (
        !erroLista && <p className="vazio">{filtrando ? "Nenhuma reserva encontrada com esses filtros." : "Você ainda não tem reservas."}</p>
      )}
    </>
  );
}
