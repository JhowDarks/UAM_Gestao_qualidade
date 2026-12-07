"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { Confirmacao } from "@/components/Confirmacao";
import { Carregando, Selo } from "@/components/Estados";
import { RequerPerfil } from "@/components/Sessao";
import { api, mensagemDe, type Inscricao, type PaginaReservas, type ProfessorResumo, type ReservaDisponivel, type TipoAtividade } from "@/lib/api";
import { dataBr, prazoCancelamentoEncerrado } from "@/lib/datas";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["ALUNO", "PROFESSOR"]}>
      <Disponiveis />
    </RequerPerfil>
  );
}

const SEM_FILTRO = { de: "", ate: "", tipoAtividadeId: "", professorId: "", somenteComVagas: false };
const TAMANHO = 20;
const foco = (id: number) => `inscrever-${id}`;

function Disponiveis() {
  const [filtro, setFiltro] = useState(SEM_FILTRO);
  const [pagina, setPagina] = useState(1);
  const [dados, setDados] = useState<PaginaReservas | null>(null); // null: primeira carga
  const [tipos, setTipos] = useState<TipoAtividade[]>([]);
  const [professores, setProfessores] = useState<ProfessorResumo[]>([]);
  const [erroLista, setErroLista] = useState("");
  const [erroApoio, setErroApoio] = useState("");
  const [erro, setErro] = useState("");
  const [sucesso, setSucesso] = useState("");
  const [versao, setVersao] = useState(0);
  const [carregando, setCarregando] = useState(false);
  const [confirmando, setConfirmando] = useState<ReservaDisponivel | null>(null);
  const [cancelando, setCancelando] = useState<ReservaDisponivel | null>(null);
  const [enviando, setEnviando] = useState<number | null>(null);
  const titulo = useRef<HTMLHeadingElement>(null);
  const periodoInvalido = Boolean(filtro.de && filtro.ate && filtro.ate < filtro.de);
  const filtrando = JSON.stringify(filtro) !== JSON.stringify(SEM_FILTRO);

  useEffect(() => {
    Promise.all([api<TipoAtividade[]>("/tipos-atividade"), api<ProfessorResumo[]>("/professores")]).then(
      ([t, p]) => {
        setTipos(t);
        setProfessores(p);
        setErroApoio("");
      },
      (e) => setErroApoio(mensagemDe(e)),
    );
  }, [versao]);

  useEffect(() => {
    if (periodoInvalido) return;
    let atual = true;
    const query = new URLSearchParams({ pagina: String(pagina), tamanho: String(TAMANHO) });
    if (filtro.de) query.set("de", filtro.de);
    if (filtro.ate) query.set("ate", filtro.ate);
    if (filtro.tipoAtividadeId) query.set("tipoAtividadeId", filtro.tipoAtividadeId);
    if (filtro.professorId) query.set("professorId", filtro.professorId);
    if (filtro.somenteComVagas) query.set("somenteComVagas", "true");
    setCarregando(true);
    api<PaginaReservas>(`/reservas/disponiveis?${query}`).then(
      (resposta) => {
        if (!atual) return;
        // Página vazia depois de cancelamentos/filtros: volta para a última existente.
        const ultima = Math.max(1, Math.ceil(resposta.total / TAMANHO));
        if (resposta.itens.length === 0 && pagina > ultima) {
          setPagina(ultima);
          return;
        }
        setDados(resposta);
        setErroLista("");
        setCarregando(false);
      },
      (e) => {
        if (!atual) return;
        setDados((antigo) => antigo ?? { itens: [], total: 0, pagina: 1, tamanho: TAMANHO });
        setErroLista(mensagemDe(e));
        setCarregando(false);
      },
    );
    return () => {
      atual = false;
    };
  }, [filtro, pagina, versao, periodoInvalido]);

  const recarregar = () => setVersao((v) => v + 1);
  const mensagens = () => {
    setSucesso("");
    setErro("");
  };

  function filtrar(novo: typeof SEM_FILTRO) {
    mensagens();
    setPagina(1);
    setFiltro(novo);
  }

  async function inscrever(r: ReservaDisponivel) {
    setConfirmando(null);
    setEnviando(r.id);
    mensagens();
    try {
      await api<Inscricao>(`/reservas/${r.id}/inscricoes`, { method: "POST" });
      setSucesso(`Inscrição em “${r.nome}” confirmada.`);
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setEnviando(null);
    recarregar();
  }

  async function cancelar(r: ReservaDisponivel) {
    setCancelando(null);
    if (r.inscricaoId === null) return;
    setEnviando(r.id);
    mensagens();
    try {
      await api<Inscricao>(`/inscricoes/${r.inscricaoId}/cancelar`, { method: "POST" });
      setSucesso(`Inscrição em “${r.nome}” cancelada.`);
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setEnviando(null);
    recarregar();
  }

  const totalPaginas = dados ? Math.max(1, Math.ceil(dados.total / TAMANHO)) : 1;
  const irPara = (n: number) => {
    setPagina(n);
    titulo.current?.focus();
  };

  return (
    <>
      <div className="titulo">
        <h1 ref={titulo} tabIndex={-1}>
          Reservas disponíveis
        </h1>
      </div>

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}
      {erroApoio && (
        <div className="erro" role="alert">
          Não foi possível carregar os filtros de tipo e professor. {erroApoio}{" "}
          <button type="button" className="secundario" onClick={recarregar}>
            Tentar novamente
          </button>
        </div>
      )}

      {confirmando && (
        <Confirmacao
          titulo="Inscrever-se nesta reserva?"
          confirmar="Inscrever-se"
          leve
          foco={foco(confirmando.id)}
          cancelar={() => setConfirmando(null)}
          aoConfirmar={() => inscrever(confirmando)}
        >
          <p className="quebra">
            “{confirmando.nome}”, {dataBr(confirmando.data)}, das {confirmando.horaInicio} às {confirmando.horaFim} ({confirmando.sala}), com {confirmando.professor}.
            Você poderá cancelar até 2 horas antes do início.
          </p>
        </Confirmacao>
      )}
      {cancelando && (
        <Confirmacao
          titulo="Cancelar inscrição?"
          confirmar="Cancelar inscrição"
          foco={foco(cancelando.id)}
          cancelar={() => setCancelando(null)}
          aoConfirmar={() => cancelar(cancelando)}
        >
          <p className="quebra">
            “{cancelando.nome}”, {dataBr(cancelando.data)}, das {cancelando.horaInicio} às {cancelando.horaFim}. O cancelamento só é permitido até 2 horas antes do início.
          </p>
        </Confirmacao>
      )}

      <section className="painel" aria-label="Filtros das reservas disponíveis">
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
            Tipo de atividade
            <select value={filtro.tipoAtividadeId} onChange={(e) => filtrar({ ...filtro, tipoAtividadeId: e.target.value })}>
              <option value="">Todos</option>
              {tipos.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.nome}
                </option>
              ))}
            </select>
          </label>
          <label>
            Professor
            <select value={filtro.professorId} onChange={(e) => filtrar({ ...filtro, professorId: e.target.value })}>
              <option value="">Todos</option>
              {professores.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.nome}
                </option>
              ))}
            </select>
          </label>
          <label className="opcao">
            <input type="checkbox" checked={filtro.somenteComVagas} onChange={(e) => filtrar({ ...filtro, somenteComVagas: e.target.checked })} />
            Somente com vagas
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
      {dados === null ? (
        <Carregando />
      ) : dados.itens.length > 0 ? (
        <div aria-busy={carregando}>
          <div className="tabela">
            <table className="cartoes larga">
              <caption className="so-leitor">Reservas disponíveis para inscrição</caption>
              <thead>
                <tr>
                  <th scope="col">Data e horário</th>
                  <th scope="col">Atividade</th>
                  <th scope="col">Sala</th>
                  <th scope="col">Professor</th>
                  <th scope="col">Vagas</th>
                  <th scope="col">Ação</th>
                </tr>
              </thead>
              <tbody>
                {dados.itens.map((r) => {
                  const prazoEncerrado = prazoCancelamentoEncerrado(r.data, r.horaInicio);
                  const rotulo = `${r.nome}, ${dataBr(r.data)} às ${r.horaInicio}`;
                  return (
                    <tr key={r.id}>
                      <td data-rotulo="Quando" className="quando">
                        {dataBr(r.data)}
                        <br />
                        {r.horaInicio}–{r.horaFim}
                      </td>
                      <td className="livre" data-rotulo="Atividade">
                        <strong>{r.nome}</strong> <span className="dica">({r.tipoAtividade})</span>
                        <span className="descricao">{r.descricao}</span>
                      </td>
                      <td className="livre" data-rotulo="Sala">
                        <span className="nome">{r.sala}</span>
                      </td>
                      <td className="livre" data-rotulo="Professor">{r.professor}</td>
                      <td data-rotulo="Vagas">
                        {r.lotada ? <Selo valor="Lotada" /> : `${r.vagas} de ${r.limiteParticipantes}`}
                        {r.inscrito && (
                          <>
                            {" "}
                            <Selo valor="Inscrito" />
                          </>
                        )}
                      </td>
                      <td data-rotulo="Ação">
                        {r.inscrito && prazoEncerrado ? (
                          <span className="descricao">
                            Prazo de cancelamento encerrado (até 2 horas antes do início). Veja em <Link href="/inscricoes">Minhas inscrições</Link>.
                          </span>
                        ) : r.inscrito ? (
                          <button id={foco(r.id)} type="button" className="perigo" aria-label={`Cancelar inscrição em ${rotulo}`} disabled={enviando === r.id} onClick={() => setCancelando(r)}>
                            Cancelar inscrição
                          </button>
                        ) : r.responsavel ? (
                          <span className="descricao">Você é o professor desta reserva.</span>
                        ) : !r.lotada ? (
                          <button id={foco(r.id)} type="button" aria-label={`Inscrever-se em ${rotulo}`} disabled={enviando === r.id} onClick={() => setConfirmando(r)}>
                            Inscrever-se
                          </button>
                        ) : null}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          {totalPaginas > 1 && (
            <div className="paginacao" role="group" aria-label="Paginação">
              <button type="button" className="secundario" disabled={pagina <= 1} onClick={() => irPara(pagina - 1)}>
                Anterior
              </button>
              <span role="status">
                Página {pagina} de {totalPaginas} ({dados.total} reservas)
              </span>
              <button type="button" className="secundario" disabled={pagina >= totalPaginas} onClick={() => irPara(pagina + 1)}>
                Próxima
              </button>
            </div>
          )}
        </div>
      ) : (
        !erroLista && (
          <p className="vazio">{filtrando ? "Nenhuma reserva disponível com esses filtros." : "Não há reservas disponíveis para inscrição no momento."}</p>
        )
      )}
    </>
  );
}
