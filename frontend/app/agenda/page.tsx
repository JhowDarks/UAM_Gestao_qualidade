"use client";

import { useEffect, useState } from "react";
import { Carregando } from "@/components/Estados";
import { TabelaReservas } from "@/components/Reservas";
import { RequerPerfil } from "@/components/Sessao";
import { api, mensagemDe, type Reserva, type Sala } from "@/lib/api";
import { dataBr, hoje } from "@/lib/datas";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["PROFESSOR", "ADMIN"]}>
      <Agenda />
    </RequerPerfil>
  );
}

function Agenda() {
  const [salas, setSalas] = useState<Sala[] | null>(null);
  const [salaId, setSalaId] = useState("");
  const [data, setData] = useState(hoje);
  // A chave evita mostrar a agenda de outra sala ou data enquanto a nova carrega.
  const [resultado, setResultado] = useState<{ chave: string; reservas: Reserva[]; erro: string } | null>(null);
  const [erroSalas, setErroSalas] = useState("");
  const [erro, setErro] = useState("");
  const [sucesso, setSucesso] = useState("");
  const [versao, setVersao] = useState(0);
  const chave = salaId && data ? `${salaId}/${data}` : "";
  const atual = resultado?.chave === chave ? resultado : null;

  useEffect(() => {
    api<Sala[]>("/salas").then(
      (s) => {
        setSalas(s);
        setErroSalas("");
      },
      (e) => setErroSalas(mensagemDe(e)),
    );
  }, [versao]);

  useEffect(() => {
    if (!chave) return;
    let vigente = true;
    api<Reserva[]>(`/salas/${salaId}/agenda?data=${data}`).then(
      (reservas) => vigente && setResultado({ chave, reservas, erro: "" }),
      (e) => vigente && setResultado({ chave, reservas: [], erro: mensagemDe(e) }),
    );
    return () => {
      vigente = false;
    };
  }, [chave, salaId, data, versao]);

  const recarregar = () => setVersao((v) => v + 1);
  const limparMensagens = () => {
    setSucesso("");
    setErro("");
  };
  const falha = erroSalas || atual?.erro;

  return (
    <>
      <div className="titulo">
        <h1 id="titulo-agenda" tabIndex={-1}>
          Agenda da sala
        </h1>
      </div>

      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}

      <section className="painel" aria-label="Escolha da sala e data">
        <div className="filtros">
          <label>
            Sala
            <select
              value={salaId}
              onChange={(e) => {
                limparMensagens();
                setSalaId(e.target.value);
              }}
            >
              <option value="" disabled>
                Selecione
              </option>
              {salas?.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.nome}
                  {s.ativa ? "" : " (inativa)"}
                </option>
              ))}
            </select>
          </label>
          <label>
            Data
            <input
              type="date"
              value={data}
              onChange={(e) => {
                limparMensagens();
                setData(e.target.value);
              }}
            />
          </label>
        </div>
      </section>

      {falha && (
        <div className="erro" role="alert">
          {falha}{" "}
          <button type="button" className="secundario" onClick={recarregar}>
            Tentar novamente
          </button>
        </div>
      )}
      {!chave ? (
        <p className="vazio">Escolha uma sala e uma data para ver os horários ocupados.</p>
      ) : !atual ? (
        <Carregando />
      ) : atual.reservas.length > 0 ? (
        <>
          <p role="status">Horários ocupados em {dataBr(data)}. Os demais estão livres.</p>
          <TabelaReservas
            reservas={atual.reservas}
            mostrarProfessor
            cancelada={(r, mensagem) => {
              limparMensagens();
              if (mensagem) setErro(mensagem);
              else setSucesso(`Reserva “${r.nome}” cancelada.`);
              document.getElementById("titulo-agenda")?.focus();
              recarregar();
            }}
          />
        </>
      ) : (
        !atual.erro && <p className="vazio" role="status">Nenhuma reserva nesta data: a sala está livre.</p>
      )}
    </>
  );
}
