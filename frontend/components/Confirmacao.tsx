"use client";

import { useEffect, useId, useRef } from "react";

/** Diálogo modal nativo: prende o foco e fecha com Esc. Começa no botão que não altera nada. */
export function Confirmacao({
  titulo,
  confirmar,
  aoConfirmar,
  cancelar,
  foco,
  leve,
  voltar = "Voltar",
  children,
}: {
  titulo: string;
  confirmar: string;
  aoConfirmar: () => void;
  cancelar: () => void;
  /** id do botão que abriu o diálogo: recebe o foco de volta. */
  foco: string;
  /** Ação sem perda (ex.: inscrever-se): o botão de confirmar não usa o estilo de perigo. */
  leve?: boolean;
  voltar?: string;
  children: React.ReactNode;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const id = useId();

  useEffect(() => {
    const atual = dialogo.current;
    if (atual && !atual.open) atual.showModal();
    return () => {
      atual?.close();
      // Depois da atualização da tela (o botão pode estar sendo reabilitado). Não tira o foco de quem já o tem.
      setTimeout(() => {
        if (!document.activeElement || document.activeElement === document.body) document.getElementById(foco)?.focus();
      });
    };
  }, [foco]);

  return (
    <dialog
      ref={dialogo}
      aria-labelledby={id}
      onKeyDown={(e) => {
        if (e.key !== "Escape") return;
        e.preventDefault();
        cancelar();
      }}
      onCancel={(e) => {
        e.preventDefault();
        cancelar();
      }}
      // O navegador pode fechar sem permitir o preventDefault: o estado precisa acompanhar.
      onClose={(e) => {
        if (e.currentTarget.isConnected && !e.currentTarget.open) cancelar();
      }}
    >
      <h2 id={id}>{titulo}</h2>
      {children}
      <div className="acoes">
        <button type="button" className="secundario" autoFocus onClick={cancelar}>
          {voltar}
        </button>
        <button type="button" className={leve ? undefined : "perigo"} onClick={aoConfirmar}>
          {confirmar}
        </button>
      </div>
    </dialog>
  );
}

const n = (qtd: number, um: string, varios: string) => (qtd === 1 ? `1 ${um}` : `${qtd} ${varios}`);

/** Quantos inscritos serão cancelados e avisados (e professores avisados) numa desativação. */
export function AvisoInscritos({ inscritos, professores = 0 }: { inscritos: number; professores?: number }) {
  if (inscritos === 0 && professores === 0) return <p>Nenhum inscrito será cancelado nem avisado.</p>;
  return (
    <p className="aviso">
      {inscritos > 0 && `${n(inscritos, "inscrição ativa será cancelada", "inscrições ativas serão canceladas")} e cada inscrito será avisado.`}
      {professores > 0 && ` ${n(professores, "professor responsável também será avisado", "professores responsáveis também serão avisados")}.`}
    </p>
  );
}
