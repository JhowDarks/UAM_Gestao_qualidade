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
  formulario,
  bloqueado,
  ocupado,
  erro,
  children,
}: {
  titulo: string;
  confirmar: string;
  /** Não é usado quando há `formulario` (quem confirma é o onSubmit). */
  aoConfirmar?: () => void;
  cancelar: () => void;
  /** id do botão que abriu o diálogo: recebe o foco de volta. */
  foco: string;
  /** Ação sem perda (ex.: inscrever-se): o botão de confirmar não usa o estilo de perigo. */
  leve?: boolean;
  voltar?: string;
  /** id de um formulário dentro do diálogo: o botão de confirmar o envia (valida os campos e aceita Enter). */
  formulario?: string;
  /** Ainda não dá para confirmar (ex.: contagens carregando). */
  bloqueado?: boolean;
  /** Envio em andamento: o diálogo não fecha até a resposta. */
  ocupado?: boolean;
  /** Falha do envio: o foco volta ao primeiro campo ou, sem campos, ao botão de voltar. */
  erro?: string;
  children: React.ReactNode;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const id = useId();
  const desistir = () => {
    if (!ocupado) cancelar();
  };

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

  // Os botões desabilitados durante o envio perdem o foco.
  useEffect(() => {
    if (erro && !ocupado) dialogo.current?.querySelector<HTMLElement>("input, .acoes button")?.focus();
  }, [erro, ocupado]);

  return (
    <dialog
      ref={dialogo}
      aria-labelledby={id}
      onKeyDown={(e) => {
        if (e.key !== "Escape") return;
        e.preventDefault();
        desistir();
      }}
      onCancel={(e) => {
        e.preventDefault();
        desistir();
      }}
      // O navegador pode fechar sem permitir o preventDefault: o estado precisa acompanhar.
      onClose={(e) => {
        if (!e.currentTarget.isConnected || e.currentTarget.open) return;
        if (ocupado) e.currentTarget.showModal();
        else cancelar();
      }}
    >
      <h2 id={id}>{titulo}</h2>
      {children}
      <div className="acoes">
        <button type="button" className="secundario" autoFocus disabled={ocupado} onClick={cancelar}>
          {voltar}
        </button>
        <button
          type={formulario ? "submit" : "button"}
          form={formulario}
          className={leve ? undefined : "perigo"}
          disabled={bloqueado || ocupado}
          onClick={formulario ? undefined : aoConfirmar}
        >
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
