"use client";

import { useEffect, useRef, useState } from "react";
import { AvisoInscritos, Confirmacao } from "@/components/Confirmacao";
import { Carregando, Selo } from "@/components/Estados";
import { RequerLogin, useSessao } from "@/components/Sessao";
import { api, ApiError, mensagemDe, type Desativacao, type Sala, type TipoSala } from "@/lib/api";

export default function Pagina() {
  return (
    <RequerLogin>
      <Salas />
    </RequerLogin>
  );
}

const SEM_FILTRO = { nome: "", tipoSalaId: "", capacidadeMinima: "", ativa: "" };
const CAPACIDADE_VALIDA = /^[1-9]\d{0,8}$/;

/** "Sala 12" não vira "Sala Sala 12". */
const nomeDaSala = (nome: string) => (/^sala(\s|$)/i.test(nome) ? nome : `Sala ${nome}`);

// Alvos para devolver o foco (S-A3).
const FOCO_NOVA = "nova-sala";
const focoEditar = (id: number) => `editar-sala-${id}`;
const focoSituacao = (id: number) => `situacao-sala-${id}`;

function focar(id: string) {
  // Se o botão sumiu (ex.: a sala saiu do filtro), o foco vai para o título.
  (document.getElementById(id) ?? document.getElementById("titulo-salas"))?.focus();
}

function Salas() {
  const admin = useSessao().usuario?.perfil === "ADMIN";
  const [filtro, setFiltro] = useState(SEM_FILTRO);
  const [tipos, setTipos] = useState<TipoSala[]>([]);
  const [lista, setLista] = useState<Sala[] | null>(null); // null: primeira carga
  const [edicao, setEdicao] = useState<Sala | "nova" | null>(null);
  const [erro, setErro] = useState(""); // falha ao desativar/reativar
  const [erroLista, setErroLista] = useState("");
  const [erroTipos, setErroTipos] = useState("");
  const [conflito, setConflito] = useState(""); // aviso de edição sobre dados desatualizados
  const [sucesso, setSucesso] = useState("");
  const [alterando, setAlterando] = useState<number | null>(null);
  const [versao, setVersao] = useState(0); // incrementar recarrega a lista com o filtro atual
  const [desativacao, setDesativacao] = useState<{ sala: Sala; contagem: Desativacao } | null>(null);
  const [motivo, setMotivo] = useState("");
  const [capacidadeIncompleta, setCapacidadeIncompleta] = useState(false); // ex.: "1e" ou "-"
  const [limpezas, setLimpezas] = useState(0); // recria o campo numérico, que guarda texto inválido
  const focoPendente = useRef<string | null>(null); // aplicado quando a lista recarregada chega
  const filtrando = Object.values(filtro).some(Boolean);
  const capacidadeInvalida =
    capacidadeIncompleta || (filtro.capacidadeMinima !== "" && !CAPACIDADE_VALIDA.test(filtro.capacidadeMinima));

  useEffect(() => {
    const alvo = focoPendente.current;
    if (!alvo) return;
    focoPendente.current = null;
    // Não tira o foco de quem já seguiu para outro campo.
    const atual = document.activeElement;
    if (!atual || atual === document.body || atual.id === alvo) focar(alvo);
  }, [lista]);

  useEffect(() => {
    api<TipoSala[]>("/tipos-sala").then(
      (t) => {
        setTipos(t);
        setErroTipos("");
      },
      (e) => setErroTipos(mensagemDe(e)),
    );
  }, [versao]);

  useEffect(() => {
    let atual = true; // false quando o filtro muda: a resposta antiga é descartada
    const query = new URLSearchParams(Object.entries(filtro).filter(([, valor]) => valor.trim()));
    // Capacidade que não é inteiro positivo não filtra (a API recusaria).
    if (!CAPACIDADE_VALIDA.test(filtro.capacidadeMinima)) query.delete("capacidadeMinima");
    api<Sala[]>(`/salas?${query}`).then(
      (salas) => {
        if (!atual) return;
        setLista(salas);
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
  }, [filtro, versao]);

  const recarregar = () => setVersao((v) => v + 1);

  // A mensagem de uma ação anterior não vale para o novo resultado.
  function filtrar(novo: typeof SEM_FILTRO) {
    setSucesso("");
    setErro("");
    setFiltro(novo);
  }

  /** Fecha o formulário somente se ele ainda for o da sala indicada. */
  function fecharDe(id: number | "nova") {
    setEdicao((atual) => (atual !== null && (atual === "nova" ? atual : atual.id) === id ? null : atual));
  }

  function abrir(alvo: Sala | "nova") {
    setConflito("");
    setSucesso("");
    setErro("");
    setEdicao(alvo);
  }

  /** Consulta quantas reservas serão canceladas antes de pedir a confirmação. */
  async function pedirDesativacao(sala: Sala) {
    setErro("");
    setSucesso("");
    setAlterando(sala.id);
    try {
      const contagem = await api<Desativacao>(`/salas/${sala.id}/desativacao`);
      setMotivo("");
      setDesativacao({ sala, contagem });
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setAlterando(null);
  }

  async function alternar(sala: Sala, motivoAdmin = "") {
    setErro("");
    setSucesso("");
    setAlterando(sala.id);
    try {
      const resposta = await api<{ reservasCanceladas?: number; inscricoesCanceladas?: number }>(`/salas/${sala.id}/${sala.ativa ? "desativar" : "reativar"}`, {
        method: "POST",
        body: sala.ativa && motivoAdmin ? { motivo: motivoAdmin } : undefined,
      });
      const canceladas = resposta?.reservasCanceladas ?? 0;
      const inscricoes = resposta?.inscricoesCanceladas ?? 0;
      setSucesso(
        `${nomeDaSala(sala.nome)} ${sala.ativa ? "desativada" : "reativada"}.` +
          (canceladas ? ` ${canceladas === 1 ? "1 reserva futura cancelada" : `${canceladas} reservas futuras canceladas`}.` : "") +
          (inscricoes ? ` ${inscricoes === 1 ? "1 inscrição cancelada" : `${inscricoes} inscrições canceladas`}.` : ""),
      );
      // O formulário aberto ficou com a versão antiga do registro.
      fecharDe(sala.id);
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setAlterando(null);
    focoPendente.current = focoSituacao(sala.id);
    recarregar();
  }

  return (
    <>
      <div className="titulo">
        <h1 id="titulo-salas" tabIndex={-1}>
          Salas
        </h1>
        {admin && (
          <button id={FOCO_NOVA} type="button" onClick={() => abrir("nova")}>
            Nova sala
          </button>
        )}
      </div>

      {desativacao && (
        <Confirmacao
          titulo={`Desativar ${nomeDaSala(desativacao.sala.nome)}?`}
          confirmar="Desativar sala"
          foco={focoSituacao(desativacao.sala.id)}
          cancelar={() => setDesativacao(null)}
          aoConfirmar={() => {
            setDesativacao(null);
            alternar(desativacao.sala, motivo.trim());
          }}
        >
          <p>
            {desativacao.contagem.reservasFuturas === 0
              ? "Nenhuma reserva futura será cancelada."
              : desativacao.contagem.reservasFuturas === 1
                ? "1 reserva futura será cancelada."
                : `${desativacao.contagem.reservasFuturas} reservas futuras serão canceladas.`}{" "}
            Reservas em andamento e passadas permanecem. Reativar a sala não restaura as canceladas.
          </p>
          <AvisoInscritos inscritos={desativacao.contagem.inscritosAtivos ?? 0} professores={desativacao.contagem.professoresAvisados ?? 0} />
          <label>
            Motivo (opcional)
            <textarea rows={3} maxLength={200} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
            <span className="dica">Aparece nos avisos enviados. Até 200 caracteres.</span>
          </label>
        </Confirmacao>
      )}

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}
      {erroTipos && (
        <div className="erro" role="alert">
          Não foi possível carregar os tipos de sala. {erroTipos}{" "}
          <button type="button" className="secundario" onClick={recarregar}>
            Tentar novamente
          </button>
        </div>
      )}

      {admin && edicao && (
        <Formulario
          // dados novos reiniciam o formulário
          key={edicao === "nova" ? "nova" : `${edicao.id}-${edicao.atualizadoEm}`}
          sala={edicao === "nova" ? null : edicao}
          tipos={tipos}
          aviso={conflito}
          fechar={() => {
            setEdicao(null);
            focar(edicao === "nova" ? FOCO_NOVA : focoEditar(edicao.id));
          }}
          recarregar={recarregar}
          desatualizado={(nova, mensagem) => {
            // Se a pessoa já abriu outro formulário, ele não é substituído.
            setEdicao((atual) => {
              if (atual === null || atual === "nova" || atual.id !== nova.id) return atual;
              setConflito(mensagem);
              return nova;
            });
          }}
          falhouFechado={setErro}
          salvo={(mensagem) => {
            const id = edicao === "nova" ? "nova" : edicao.id;
            fecharDe(id);
            focoPendente.current = id === "nova" ? FOCO_NOVA : focoEditar(id);
            setSucesso(mensagem);
            recarregar();
          }}
        />
      )}

      <section className="painel" aria-label="Busca de salas">
        <div className="filtros">
          <label>
            Nome
            <input type="search" value={filtro.nome} onChange={(e) => filtrar({ ...filtro, nome: e.target.value })} />
          </label>
          <label>
            Tipo
            <select value={filtro.tipoSalaId} onChange={(e) => filtrar({ ...filtro, tipoSalaId: e.target.value })}>
              <option value="">Todos os tipos</option>
              {tipos.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.nome}
                </option>
              ))}
            </select>
          </label>
          <label>
            Capacidade mínima
            <input
              key={limpezas}
              type="number"
              aria-invalid={capacidadeInvalida}
              aria-describedby={capacidadeInvalida ? "erro-capacidade" : undefined}
              min={1}
              step={1}
              inputMode="numeric"
              value={filtro.capacidadeMinima}
              // onInput: o React não dispara onChange enquanto o navegador considera o número incompleto.
              onInput={(e) => {
                setCapacidadeIncompleta(e.currentTarget.validity.badInput);
                filtrar({ ...filtro, capacidadeMinima: e.currentTarget.value });
              }}
            />
          </label>
          {admin && (
            <label>
              Situação
              <select value={filtro.ativa} onChange={(e) => filtrar({ ...filtro, ativa: e.target.value })}>
                <option value="">Todas</option>
                <option value="true">Ativas</option>
                <option value="false">Inativas</option>
              </select>
            </label>
          )}
          {(filtrando || capacidadeInvalida) && (
            <button
              type="button"
              className="secundario"
              onClick={() => {
                filtrar(SEM_FILTRO);
                setCapacidadeIncompleta(false);
                setLimpezas((n) => n + 1);
              }}
            >
              Limpar filtros
            </button>
          )}
        </div>
        {capacidadeInvalida && (
          <p id="erro-capacidade" className="aviso aviso-campo" role="alert">
            Capacidade mínima inválida: digite um número inteiro maior que zero, com até 9 dígitos. Esse filtro não foi aplicado.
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
        <div className="tabela">
          <table className={admin ? "cartoes larga" : "cartoes"}>
            <thead>
              <tr>
                <th scope="col">Nome</th>
                <th scope="col">Tipo</th>
                <th scope="col">Capacidade</th>
                <th scope="col">Localização</th>
                {admin && (
                  <>
                    <th scope="col">Situação</th>
                    <th scope="col">Ações</th>
                  </>
                )}
              </tr>
            </thead>
            <tbody>
              {lista.map((s) => (
                <tr key={s.id}>
                  <td className="livre" data-rotulo="Nome">{s.nome}</td>
                  <td data-rotulo="Tipo">{s.tipoSala}</td>
                  <td data-rotulo="Capacidade">{s.capacidade}</td>
                  <td className="livre" data-rotulo="Localização">{s.localizacao}</td>
                  {admin && (
                    <>
                      <td data-rotulo="Situação">
                        <Selo valor={s.ativa ? "Ativa" : "Inativa"} />
                      </td>
                      <td>
                        <div className="acoes">
                          <button id={focoEditar(s.id)} type="button" className="secundario" aria-label={`Editar ${s.nome}`} onClick={() => abrir(s)}>
                            Editar
                          </button>
                          <button
                            id={focoSituacao(s.id)}
                            type="button"
                            className={s.ativa ? "perigo" : "secundario"}
                            aria-label={`${s.ativa ? "Desativar" : "Reativar"} ${s.nome}`}
                            disabled={alterando === s.id}
                            onClick={() => (s.ativa ? pedirDesativacao(s) : alternar(s))}
                          >
                            {s.ativa ? "Desativar" : "Reativar"}
                          </button>
                        </div>
                      </td>
                    </>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
        !erroLista && (
          <p className="vazio">{filtrando ? "Nenhuma sala encontrada com esses filtros." : "Nenhuma sala cadastrada."}</p>
        )
      )}
    </>
  );
}

interface PropsFormulario {
  sala: Sala | null; // null: cadastro
  tipos: TipoSala[];
  aviso: string;
  fechar: () => void;
  salvo: (mensagem: string) => void;
  /** Falha do envio quando o formulário já foi fechado ou trocado. */
  falhouFechado: (mensagem: string) => void;
  recarregar: () => void;
  desatualizado: (nova: Sala, mensagem: string) => void;
}

function Formulario({ sala, tipos, aviso, fechar, salvo, falhouFechado, recarregar, desatualizado }: PropsFormulario) {
  const [form, setForm] = useState({
    nome: sala?.nome ?? "",
    tipoSalaId: sala ? String(sala.tipoSalaId) : "",
    capacidade: sala ? String(sala.capacidade) : "",
    localizacao: sala?.localizacao ?? "",
  });
  const [erro, setErro] = useState(aviso);
  const [enviando, setEnviando] = useState(false);
  const montado = useRef(true);
  useEffect(() => {
    montado.current = true;
    return () => {
      montado.current = false;
    };
  }, []);

  async function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    setErro("");
    setEnviando(true);
    const dados = { ...form, tipoSalaId: Number(form.tipoSalaId), capacidade: Number(form.capacidade) };
    try {
      if (sala) {
        await api(`/salas/${sala.id}`, { method: "PUT", body: { ...dados, atualizadoEm: sala.atualizadoEm } });
      } else {
        await api("/salas", { method: "POST", body: dados });
      }
      salvo(`${nomeDaSala(form.nome.trim())} ${sala ? "atualizada" : "cadastrada"}.`);
    } catch (e) {
      if (!montado.current) falhouFechado(`${nomeDaSala(form.nome.trim())} não foi salva. ${mensagemDe(e)}`);
      setErro(mensagemDe(e));
      setEnviando(false);
      if (!sala || !(e instanceof ApiError) || e.status !== 409) return;
      recarregar();
      // 409 também é "nome já em uso": só troca o formulário se o registro mudou de fato.
      const nova = await api<Sala>(`/salas/${sala.id}`).catch(() => null);
      if (nova && nova.atualizadoEm !== sala.atualizadoEm)
        desatualizado(
          nova,
          "A sala foi alterada por outra pessoa. Os dados foram recarregados e o que você digitou foi descartado. Revise e salve novamente.",
        );
    }
  }

  const titulo = sala ? `Editar ${sala.nome}` : "Nova sala";

  return (
    <form
      className="painel coluna"
      aria-label={titulo}
      onSubmit={enviar}
      // Erro do envio anterior some ao alterar um campo ou quando o navegador bloqueia o novo envio.
      onChange={() => setErro("")}
      onInvalid={() => setErro("")}
    >
      <h2>{titulo}</h2>
      <label>
        Nome
        <input name="nome" required autoFocus maxLength={100} value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
      </label>
      <label>
        Tipo
        <select name="tipoSalaId" required value={form.tipoSalaId} onChange={(e) => setForm({ ...form, tipoSalaId: e.target.value })}>
          <option value="" disabled>
            Selecione
          </option>
          {tipos.map((t) => (
            <option key={t.id} value={t.id}>
              {t.nome}
            </option>
          ))}
        </select>
      </label>
      <label>
        Capacidade (pessoas)
        <input
          name="capacidade"
          type="number"
          required
          min={1}
          max={100000}
          step={1}
          inputMode="numeric"
          value={form.capacidade}
          onChange={(e) => setForm({ ...form, capacidade: e.target.value })}
        />
      </label>
      <label>
        Localização
        <input name="localizacao" required maxLength={150} value={form.localizacao} onChange={(e) => setForm({ ...form, localizacao: e.target.value })} />
      </label>
      {erro && <p className="erro" role="alert">{erro}</p>}
      <div className="acoes">
        <button disabled={enviando}>{enviando ? "Salvando…" : "Salvar"}</button>
        <button type="button" className="secundario" onClick={fechar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}
