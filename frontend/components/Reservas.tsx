"use client";

import { useState } from "react";
import { Confirmacao } from "@/components/Confirmacao";
import { Selo } from "@/components/Estados";
import { Participantes } from "@/components/Participantes";
import { useSessao } from "@/components/Sessao";
import { api, mensagemDe, type Reserva } from "@/lib/api";
import { dataBr } from "@/lib/datas";

const focoCancelarReserva = (id: number) => `cancelar-reserva-${id}`;
const focoParticipantes = (id: number) => `participantes-reserva-${id}`;
export const focoEditarReserva = (id: number) => `editar-reserva-${id}`;

/** Lista de reservas com as ações permitidas ao usuário (a API é quem autoriza). */
export function TabelaReservas({
  reservas,
  mostrarProfessor,
  editar,
  cancelada,
}: {
  reservas: Reserva[];
  mostrarProfessor?: boolean;
  editar?: (reserva: Reserva) => void;
  /** Chamado após a tentativa de cancelamento: erro vazio indica sucesso. */
  cancelada: (reserva: Reserva, erro: string) => void;
}) {
  const usuario = useSessao().usuario;
  const [confirmando, setConfirmando] = useState<Reserva | null>(null);
  const [enviando, setEnviando] = useState<number | null>(null);
  const [motivo, setMotivo] = useState("");
  const [verInscritos, setVerInscritos] = useState<Reserva | null>(null);

  const admin = usuario?.perfil === "ADMIN";

  async function cancelar(reserva: Reserva) {
    const texto = motivo.trim();
    setConfirmando(null);
    setMotivo("");
    setEnviando(reserva.id);
    let erro = "";
    try {
      // Só o administrador informa motivo; em branco, segue sem corpo.
      await api(`/reservas/${reserva.id}/cancelar`, { method: "POST", body: admin && texto ? { motivo: texto } : undefined });
    } catch (e) {
      erro = mensagemDe(e);
    }
    setEnviando(null);
    cancelada(reserva, erro);
  }

  return (
    <>
      {verInscritos && (
        <Participantes reserva={verInscritos} foco={focoParticipantes(verInscritos.id)} fechar={() => setVerInscritos(null)} />
      )}
      {confirmando && (
        <Confirmacao
          titulo="Cancelar reserva?"
          confirmar="Cancelar reserva"
          foco={focoCancelarReserva(confirmando.id)}
          cancelar={() => {
            setConfirmando(null);
            setMotivo("");
          }}
          aoConfirmar={() => cancelar(confirmando)}
        >
          <p className="quebra">
            “{confirmando.nome}”, {dataBr(confirmando.data)}, das {confirmando.horaInicio} às {confirmando.horaFim} ({confirmando.sala}).
            O cancelamento não pode ser desfeito.
          </p>
          {(confirmando.inscritos ?? 0) > 0 && (
            <p className="aviso">
              {confirmando.inscritos === 1 ? "1 inscrito será cancelado e avisado." : `${confirmando.inscritos} inscritos serão cancelados e avisados.`}
            </p>
          )}
          {admin && <p className="aviso">O professor responsável também será avisado.</p>}
          {admin && (
            <label>
              Motivo (opcional)
              <textarea rows={3} maxLength={200} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
              <span className="dica">Aparece no aviso enviado aos inscritos. Até 200 caracteres.</span>
            </label>
          )}
        </Confirmacao>
      )}
      <div className="tabela">
        <table className="cartoes larga">
          <thead>
            <tr>
              <th scope="col">Data e horário</th>
              <th scope="col">Atividade</th>
              <th scope="col">Sala</th>
              {mostrarProfessor && <th scope="col">Professor</th>}
              <th scope="col">Inscritos</th>
              <th scope="col">Situação</th>
              <th scope="col">Ações</th>
            </tr>
          </thead>
          <tbody>
            {reservas.map((r) => {
              const aberta = r.status === "CONFIRMADA" && !r.encerrada;
              const dono = usuario?.id === r.professorId;
              // Reserva em andamento em sala desativada só pode ser cancelada.
              const travada = r.iniciada && !r.salaAtiva;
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
                  {mostrarProfessor && <td className="livre" data-rotulo="Professor">{r.professor}</td>}
                  <td data-rotulo="Inscritos">{r.inscritos === undefined ? `Limite ${r.limiteParticipantes}` : `${r.inscritos} de ${r.limiteParticipantes}`}</td>
                  <td data-rotulo="Situação">
                    <Selo valor={r.status} />
                    {r.status === "CONFIRMADA" && r.encerrada && <span className="dica"> Encerrada</span>}
                  </td>
                  <td>
                    {aberta && (dono || usuario?.perfil === "ADMIN") && (
                      <div className="acoes">
                        <button id={focoParticipantes(r.id)} type="button" className="secundario" aria-label={`Participantes de ${rotulo}`} onClick={() => setVerInscritos(r)}>
                          Participantes
                        </button>
                        {dono && editar && !travada && (
                          <button id={focoEditarReserva(r.id)} type="button" className="secundario" aria-label={`Editar ${rotulo}`} onClick={() => editar(r)}>
                            Editar
                          </button>
                        )}
                        <button id={focoCancelarReserva(r.id)} type="button" className="perigo" aria-label={`Cancelar ${rotulo}`} disabled={enviando === r.id} onClick={() => setConfirmando(r)}>
                          Cancelar
                        </button>
                      </div>
                    )}
                    {aberta && dono && editar && travada && (
                      <span className="descricao">Sala desativada: a reserva em andamento não pode ser editada, só cancelada.</span>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </>
  );
}
