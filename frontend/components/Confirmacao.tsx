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
