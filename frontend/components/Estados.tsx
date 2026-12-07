export function Carregando() {
  return (
    <p className="carregando" role="status">
      Carregando…
    </p>
  );
}

const TONS: Record<string, string> = {
  ATIVO: "ok",
  Ativa: "ok",
  APROVADA: "ok",
  INATIVO: "off",
  Inativa: "off",
  EXCLUIDO: "off",
  REJEITADA: "off",
  PENDENTE: "espera",
  CONFIRMADA: "ok",
  CANCELADA: "off",
  ATIVA: "ok",
  Lotada: "off",
  Inscrito: "ok",
};

export function Selo({ valor }: { valor: string }) {
  return <span className={`selo ${TONS[valor] ?? ""}`}>{valor}</span>;
}
