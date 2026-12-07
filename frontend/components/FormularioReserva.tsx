"use client";

import { useEffect, useState } from "react";
import { api, ApiError, mensagemDe, type Reserva, type Sala, type TipoAtividade } from "@/lib/api";
import { hoje, REGRA_MESMO_DIA, semAntecedencia } from "@/lib/datas";

export type Preenchimento = Partial<Record<"salaId" | "data" | "horaInicio" | "horaFim", string>>;

export function FormularioReserva({
  reserva,
  inicial,
  salas,
  tipos,
  fechar,
  salvo,
  desatualizada,
  aviso,
}: {
  reserva: Reserva | null; // null: nova
  inicial: Preenchimento;
  salas: Sala[];
  tipos: TipoAtividade[];
  fechar: () => void;
  salvo: (mensagem: string) => void;
  /** A reserva mudou no servidor enquanto era editada. */
  desatualizada: (nova: Reserva) => void;
  aviso: string;
}) {
  const [form, setForm] = useState({
    nome: reserva?.nome ?? "",
    descricao: reserva?.descricao ?? "",
    tipoAtividadeId: reserva ? String(reserva.tipoAtividadeId) : "",
    salaId: reserva ? String(reserva.salaId) : (inicial.salaId ?? ""),
    data: reserva?.data ?? inicial.data ?? "",
    horaInicio: reserva?.horaInicio ?? inicial.horaInicio ?? "",
    horaFim: reserva?.horaFim ?? inicial.horaFim ?? "",
    limiteParticipantes: reserva ? String(reserva.limiteParticipantes) : "",
  });
  const [erro, setErro] = useState(aviso);
  const [enviando, setEnviando] = useState(false);
  const emAndamento = Boolean(reserva?.iniciada);
  const inscritos = reserva?.inscritos ?? 0;
  const comInscritos = inscritos > 0;
  const horarioTravado = emAndamento || comInscritos; // data, início e fim
  const minimoLimite = Math.max(1, inscritos);
  const sala = salas.find((s) => String(s.id) === form.salaId);
  const horarioInvalido = Boolean(form.horaInicio && form.horaFim && form.horaFim <= form.horaInicio);

  // A antecedência de 6h vale só na criação.
  const cedoDemais = !reserva && semAntecedencia(form.data, form.horaInicio);

  useEffect(() => {
    document.getElementById("reserva-nome")?.focus();
  }, []);

  const campo = (nome: keyof typeof form) => ({
    name: nome,
    value: form[nome],
    onChange: (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) =>
      setForm({ ...form, [nome]: e.target.value }),
  });

  async function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    if (horarioInvalido) return;
    // Recalculado no envio: o tempo passa com o formulário aberto.
    if (!reserva && semAntecedencia(form.data, form.horaInicio)) {
      // Se o aviso já está na tela (cedoDemais), repetir a mensagem como erro duplicaria o texto.
      if (!cedoDemais) setErro(REGRA_MESMO_DIA);
      return;
    }
    setErro("");
    setEnviando(true);
    const dados = {
      ...form,
      tipoAtividadeId: Number(form.tipoAtividadeId),
      salaId: Number(form.salaId),
      limiteParticipantes: Number(form.limiteParticipantes),
    };
    try {
      if (reserva) await api(`/reservas/${reserva.id}`, { method: "PUT", body: { ...dados, atualizadoEm: reserva.atualizadoEm } });
      else await api("/reservas", { method: "POST", body: dados });
      salvo(`Reserva “${form.nome.trim()}” ${reserva ? "atualizada" : "criada"}.`);
    } catch (e) {
      setErro(mensagemDe(e));
      setEnviando(false);
      if (!reserva || !(e instanceof ApiError) || e.status !== 409) return;
      // 409 também é conflito de horário: só recarrega o formulário se o registro mudou de fato.
      const nova = await api<Reserva>(`/reservas/${reserva.id}`).catch(() => null);
      if (nova && nova.atualizadoEm !== reserva.atualizadoEm) desatualizada(nova);
    }
  }

  const titulo = reserva ? `Editar reserva` : "Nova reserva";

  return (
    <form className="painel coluna" aria-label={titulo} onSubmit={enviar} onChange={() => setErro("")} onInvalid={() => setErro("")}>
      <h2>{titulo}</h2>
      {emAndamento && <p className="aviso">Reserva em andamento: a data e o início não podem ser alterados.</p>}
      {comInscritos && !emAndamento && (
        <p id="aviso-inscritos" className="aviso">
          Há {inscritos} {inscritos === 1 ? "inscrito" : "inscritos"} nesta reserva: a data, o início e o fim não podem ser alterados. Para mudar o horário, cancele a reserva e crie outra.
        </p>
      )}
      <label>
        Nome da atividade
        <input id="reserva-nome" required maxLength={100} {...campo("nome")} />
      </label>
      <label>
        Tipo de atividade
        <select required {...campo("tipoAtividadeId")}>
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
      <label className="inteiro">
        Descrição
        <textarea required maxLength={1000} rows={3} {...campo("descricao")} />
      </label>
      <label>
        Sala
        <select required {...campo("salaId")}>
          <option value="" disabled>
            Selecione
          </option>
          {salas.map((s) => (
            <option key={s.id} value={s.id}>
              {s.nome} ({s.capacidade} pessoas)
            </option>
          ))}
        </select>
      </label>
      <label>
        Data
        <input type="date" required min={horarioTravado ? undefined : hoje()} disabled={horarioTravado} {...campo("data")} />
      </label>
      <label>
        Início
        <input type="time" required disabled={horarioTravado} aria-invalid={cedoDemais} aria-describedby={reserva ? undefined : "regra-antecedencia"} {...campo("horaInicio")} />
      </label>
      <label>
        Fim
        <input
          type="time"
          required
          disabled={horarioTravado}
          aria-invalid={horarioInvalido}
          aria-describedby={horarioInvalido ? "erro-horario" : undefined}
          {...campo("horaFim")}
        />
      </label>
      <label>
        Limite de participantes
        <input type="number" required min={minimoLimite} max={sala?.capacidade} step={1} inputMode="numeric" aria-describedby="dica-limite" {...campo("limiteParticipantes")} />
        <span id="dica-limite" className="dica">
          {sala ? `De ${minimoLimite} a ${sala.capacidade} (capacidade da sala).` : "Limitado à capacidade da sala escolhida."}
          {comInscritos && ` Mínimo ${inscritos}: não pode ser menor que o número de inscritos.`}
        </span>
      </label>
      {!reserva && (
        <p id="regra-antecedencia" className={cedoDemais ? "aviso" : "dica"} role={cedoDemais ? "alert" : undefined}>
          {REGRA_MESMO_DIA}
        </p>
      )}
      {horarioInvalido && (
        <p id="erro-horario" className="aviso" role="alert">
          O horário de fim deve ser depois do início.
        </p>
      )}
      {erro && <p className="erro" role="alert">{erro}</p>}
      <div className="acoes">
        <button disabled={enviando}>{enviando ? "Salvando…" : "Salvar"}</button>
        <button type="button" className="secundario" onClick={fechar}>
          Descartar
        </button>
      </div>
    </form>
  );
}
