"use client";

import { useEffect, useState } from "react";
import { Confirmacao } from "@/components/Confirmacao";
import { Carregando, Selo } from "@/components/Estados";
import { RequerPerfil } from "@/components/Sessao";
import { api, mensagemDe, type Inscricao } from "@/lib/api";
import { dataBr, prazoBr } from "@/lib/datas";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["ALUNO", "PROFESSOR"]}>
      <MinhasInscricoes />
    </RequerPerfil>
  );
}

const SEM_FILTRO = { de: "", ate: "", status: "" };
const foco = (id: number) => `cancelar-inscricao-${id}`;

function MinhasInscricoes() {
  const [filtro, setFiltro] = useState(SEM_FILTRO);
  const [lista, setLista] = useState<Inscricao[] | null>(null); // null: primeira carga
  const [erroLista, setErroLista] = useState("");
  const [erro, setErro] = useState("");
  const [sucesso, setSucesso] = useState("");
  const [versao, setVersao] = useState(0);
  const [confirmando, setConfirmando] = useState<Inscricao | null>(null);
  const [enviando, setEnviando] = useState<number | null>(null);
  const periodoInvalido = Boolean(filtro.de && filtro.ate && filtro.ate < filtro.de);
  const filtrando = Object.values(filtro).some(Boolean);

  useEffect(() => {
    if (periodoInvalido) return;
    let atual = true;
    const query = new URLSearchParams(Object.entries(filtro).filter(([, valor]) => valor));
    api<Inscricao[]>(`/inscricoes/minhas?${query}`).then(
      (itens) => {
        if (!atual) return;
        setLista(itens);
        setErroLista("");
      },
      (e) => {
        if (!atual) return;
        setLista((antiga) => antiga ?? []);
        setErroLista(mensagemDe(e));
      },
    );
    return () => {
      atual = false;
    };
  }, [filtro, versao, periodoInvalido]);

  const recarregar = () => setVersao((v) => v + 1);

  function filtrar(novo: typeof SEM_FILTRO) {
    setSucesso("");
    setErro("");
    setFiltro(novo);
  }

  async function cancelar(i: Inscricao) {
    setConfirmando(null);
    setEnviando(i.id);
    setSucesso("");
    setErro("");
    try {
      await api<Inscricao>(`/inscricoes/${i.id}/cancelar`, { method: "POST" });
      setSucesso(`Inscrição em “${i.reservaNome}” cancelada.`);
    } catch (e) {
      setErro(mensagemDe(e));
    }
    setEnviando(null);
    recarregar();
  }

  return (
    <>
      <div className="titulo">
        <h1>Minhas inscrições</h1>
      </div>

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}

      {confirmando && (
        <Confirmacao
          titulo="Cancelar inscrição?"
          confirmar="Cancelar inscrição"
          foco={foco(confirmando.id)}
          cancelar={() => setConfirmando(null)}
          aoConfirmar={() => cancelar(confirmando)}
        >
          <p className="quebra">
            “{confirmando.reservaNome}”, {dataBr(confirmando.data)}, das {confirmando.horaInicio} às {confirmando.horaFim} ({confirmando.sala}).
          </p>
        </Confirmacao>
      )}

      <section className="painel" aria-label="Filtros das inscrições">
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
              <option value="ATIVA">Ativas</option>
              <option value="CANCELADA">Canceladas</option>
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
        <div className="tabela">
          <table className="cartoes larga">
            <caption className="so-leitor">Minhas inscrições</caption>
            <thead>
              <tr>
                <th scope="col">Data e horário</th>
                <th scope="col">Atividade</th>
                <th scope="col">Sala</th>
                <th scope="col">Professor</th>
                <th scope="col">Situação</th>
                <th scope="col">Ação</th>
              </tr>
            </thead>
            <tbody>
              {lista.map((i) => {
                const rotulo = `${i.reservaNome}, ${dataBr(i.data)} às ${i.horaInicio}`;
                return (
                  <tr key={i.id}>
                    <td data-rotulo="Quando" className="quando">
                      {dataBr(i.data)}
                      <br />
                      {i.horaInicio}–{i.horaFim}
                    </td>
                    <td className="livre" data-rotulo="Atividade">
                      <strong>{i.reservaNome}</strong> <span className="dica">({i.tipoAtividade})</span>
                    </td>
                    <td className="livre" data-rotulo="Sala">
                      <span className="nome">{i.sala}</span>
                    </td>
                    <td className="livre" data-rotulo="Professor">{i.professor}</td>
                    <td data-rotulo="Situação">
                      <Selo valor={i.status} />
                      {i.status === "CANCELADA" && i.reservaStatus === "CANCELADA" && <span className="descricao">Reserva cancelada.</span>}
                    </td>
                    <td data-rotulo="Ação">
                      {i.status === "ATIVA" &&
                        (i.podeCancelar ? (
                          <>
                            <button id={foco(i.id)} type="button" className="perigo" aria-label={`Cancelar inscrição em ${rotulo}`} disabled={enviando === i.id} onClick={() => setConfirmando(i)}>
                              Cancelar inscrição
                            </button>
                            <span className="descricao">Cancelamento até {prazoBr(i.cancelavelAte)}.</span>
                          </>
                        ) : (
                          <span className="descricao">O prazo para cancelar terminou em {prazoBr(i.cancelavelAte)}.</span>
                        ))}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : (
        !erroLista && <p className="vazio">{filtrando ? "Nenhuma inscrição encontrada com esses filtros." : "Você ainda não tem inscrições. Veja as reservas disponíveis."}</p>
      )}
    </>
  );
}
