"use client";

import { useEffect, useId, useRef, useState } from "react";
import { Carregando } from "@/components/Estados";
import { api, mensagemDe, type Participantes as Dados, type Reserva } from "@/lib/api";
import { dataBr, instanteBr } from "@/lib/datas";

/** Diálogo com os inscritos ATIVOS da reserva (professor responsável ou admin; a API autoriza). */
export function Participantes({ reserva, fechar, foco }: { reserva: Reserva; fechar: () => void; foco: string }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const id = useId();
  const [dados, setDados] = useState<Dados | null>(null);
  const [erro, setErro] = useState("");
  const [versao, setVersao] = useState(0);

  useEffect(() => {
    const atual = dialogo.current;
    if (atual && !atual.open) atual.showModal();
    return () => {
      atual?.close();
      setTimeout(() => document.getElementById(foco)?.focus());
    };
  }, [foco]);

  useEffect(() => {
    let ativo = true;
    api<Dados>(`/reservas/${reserva.id}/participantes`).then(
      (d) => {
        if (!ativo) return;
        setDados(d);
        setErro("");
      },
      (e) => ativo && setErro(mensagemDe(e)),
    );
    return () => {
      ativo = false;
    };
  }, [reserva.id, versao]);

  return (
    <dialog
      ref={dialogo}
      className="largo"
      aria-labelledby={id}
      onCancel={(e) => {
        e.preventDefault();
        fechar();
      }}
      onClose={(e) => {
        if (e.currentTarget.isConnected && !e.currentTarget.open) fechar();
      }}
    >
      <h2 id={id}>Participantes</h2>
      <p className="quebra contagem">
        “{reserva.nome}”, {dataBr(reserva.data)}, das {reserva.horaInicio} às {reserva.horaFim} ({reserva.sala}).
      </p>
      {erro && (
        <div className="erro" role="alert">
          {erro}{" "}
          <button type="button" className="secundario" onClick={() => setVersao((v) => v + 1)}>
            Tentar novamente
          </button>
        </div>
      )}
      {!dados && !erro && <Carregando />}
      {dados && (
        <>
          <p role="status">
            <strong>{dados.total}</strong> de {dados.limiteParticipantes} vagas ocupadas ({dados.vagas} {dados.vagas === 1 ? "disponível" : "disponíveis"}).
          </p>
          {dados.participantes.length > 0 ? (
            <div className="tabela">
              <table className="cartoes">
                <caption className="so-leitor">Participantes inscritos</caption>
                <thead>
                  <tr>
                    <th scope="col">Nome</th>
                    <th scope="col">E-mail</th>
                    <th scope="col">Perfil</th>
                    <th scope="col">Inscrito em</th>
                  </tr>
                </thead>
                <tbody>
                  {dados.participantes.map((p) => (
                    <tr key={p.inscricaoId}>
                      <td className="livre" data-rotulo="Nome">{p.nome}</td>
                      <td className="livre" data-rotulo="E-mail">{p.email}</td>
                      <td data-rotulo="Perfil">{p.perfil}</td>
                      <td data-rotulo="Inscrito em">{instanteBr(p.inscritoEm)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <p className="vazio">Ainda não há inscritos nesta reserva.</p>
          )}
        </>
      )}
      <div className="acoes">
        <button type="button" className="secundario" autoFocus onClick={fechar}>
          Fechar
        </button>
      </div>
    </dialog>
  );
}
