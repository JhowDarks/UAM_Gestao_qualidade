"use client";

import Link from "next/link";
import { useRef, useState } from "react";
import { Carregando } from "@/components/Estados";
import { RequerPerfil } from "@/components/Sessao";
import { api, mensagemDe, type Sala } from "@/lib/api";
import { dataBr, hoje, REGRA_MESMO_DIA, semAntecedencia } from "@/lib/datas";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["PROFESSOR"]}>
      <Disponibilidade />
    </RequerPerfil>
  );
}

type Periodo = { data: string; horaInicio: string; horaFim: string };

function Disponibilidade() {
  const [form, setForm] = useState<Periodo>({ data: "", horaInicio: "", horaFim: "" });
  const [resultado, setResultado] = useState<{ periodo: Periodo; salas: Sala[] } | null>(null);
  const [erro, setErro] = useState("");
  const [buscando, setBuscando] = useState(false);
  const pedido = useRef(0); // descarta a resposta de uma busca cujo período já mudou
  const horarioInvalido = Boolean(form.horaInicio && form.horaFim && form.horaFim <= form.horaInicio);

  const cedoDemais = semAntecedencia(form.data, form.horaInicio);

  const campo = (nome: keyof Periodo) => ({
    value: form[nome],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
      pedido.current++;
      setForm({ ...form, [nome]: e.target.value });
      setResultado(null);
      setErro("");
      setBuscando(false);
    },
  });

  async function buscar(evento: React.FormEvent) {
    evento.preventDefault();
    if (horarioInvalido) return;
    const numero = ++pedido.current;
    setErro("");
    setResultado(null);
    setBuscando(true);
    try {
      const salas = await api<Sala[]>(`/salas/disponibilidade?${new URLSearchParams(form)}`);
      if (numero !== pedido.current) return;
      setResultado({ periodo: form, salas });
    } catch (e) {
      if (numero !== pedido.current) return;
      setErro(mensagemDe(e));
    }
    setBuscando(false);
  }

  return (
    <>
      <div className="titulo">
        <h1>Disponibilidade de salas</h1>
      </div>

      <form className="painel" aria-label="Período desejado" onSubmit={buscar}>
        <div className="filtros">
          <label>
            Data
            <input type="date" required min={hoje()} {...campo("data")} />
          </label>
          <label>
            Início
            <input type="time" required aria-invalid={cedoDemais} aria-describedby="regra-antecedencia" {...campo("horaInicio")} />
          </label>
          <label>
            Fim
            <input type="time" required aria-invalid={horarioInvalido} {...campo("horaFim")} />
          </label>
          <button disabled={buscando}>Buscar salas livres</button>
        </div>
        <p id="regra-antecedencia" className={`aviso-campo ${cedoDemais ? "aviso" : "dica"}`} role={cedoDemais ? "alert" : undefined}>
          {REGRA_MESMO_DIA}
          {cedoDemais && " Você pode consultar as salas livres, mas não reservar este horário."}
        </p>
        {horarioInvalido && (
          <p className="aviso aviso-campo" role="alert">
            O horário de fim deve ser depois do início.
          </p>
        )}
      </form>

      {erro && <p className="erro" role="alert">{erro}</p>}
      {buscando && <Carregando />}
      {resultado &&
        (resultado.salas.length > 0 ? (
          <>
            <p role="status">
              Salas livres em {dataBr(resultado.periodo.data)}, das {resultado.periodo.horaInicio} às {resultado.periodo.horaFim}:
            </p>
            <div className="tabela">
              <table className="cartoes">
                <thead>
                  <tr>
                    <th scope="col">Nome</th>
                    <th scope="col">Tipo</th>
                    <th scope="col">Capacidade</th>
                    <th scope="col">Localização</th>
                    <th scope="col">Ações</th>
                  </tr>
                </thead>
                <tbody>
                  {resultado.salas.map((s) => (
                    <tr key={s.id}>
                      <td className="livre" data-rotulo="Nome">{s.nome}</td>
                      <td data-rotulo="Tipo">{s.tipoSala}</td>
                      <td data-rotulo="Capacidade">{s.capacidade}</td>
                      <td className="livre" data-rotulo="Localização">{s.localizacao}</td>
                      <td>
                        {semAntecedencia(resultado.periodo.data, resultado.periodo.horaInicio) ? (
                          <span className="dica">Menos de 6 horas de antecedência</span>
                        ) : (
                          <Link
                            className="botao"
                            aria-label={`Reservar ${s.nome}`}
                            href={`/reservas?${new URLSearchParams({ salaId: String(s.id), ...resultado.periodo })}`}
                          >
                            Reservar
                          </Link>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        ) : (
          <p className="vazio" role="status">Nenhuma sala livre nesse período.</p>
        ))}
    </>
  );
}
