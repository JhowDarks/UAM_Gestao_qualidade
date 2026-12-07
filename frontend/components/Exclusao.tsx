"use client";

import { useEffect, useState } from "react";
import { Carregando } from "@/components/Estados";
import { api, mensagemDe, type Exclusao } from "@/lib/api";

/** Prévia do que a exclusão vai cancelar. Sem ela (carregando ou com erro), não se confirma. */
export function useContagemExclusao(caminho: string) {
  const [contagem, setContagem] = useState<Exclusao | null>(null);
  const [erro, setErro] = useState("");

  useEffect(() => {
    let atual = true;
    api<Exclusao>(caminho).then(
      (c) => atual && setContagem(c),
      (e) => atual && setErro(mensagemDe(e)),
    );
    return () => {
      atual = false;
    };
  }, [caminho]);

  return { contagem, erro };
}

export function ResumoExclusao({ contagem, erro }: { contagem: Exclusao | null; erro: string }) {
  if (erro) return <p className="erro" role="alert">{erro}</p>;
  if (!contagem) return <Carregando />;
  return (
    <ul className="aviso">
      <li>Reservas futuras como professor que serão canceladas: {contagem.reservasCanceladas}</li>
      <li>Inscritos nessas reservas que serão avisados: {contagem.inscritosAvisados}</li>
      <li>Inscrições futuras próprias que serão canceladas: {contagem.inscricoesCanceladas}</li>
    </ul>
  );
}
