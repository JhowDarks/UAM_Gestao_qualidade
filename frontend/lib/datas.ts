/** Hoje no fuso do sistema (yyyy-MM-dd), independentemente do fuso do navegador. */
export const hoje = () => new Intl.DateTimeFormat("en-CA", { timeZone: "America/Sao_Paulo" }).format(new Date());

export const dataBr = (data: string) => data.split("-").reverse().join("/");

export const REGRA_MESMO_DIA = "Para reservar no mesmo dia, o início precisa ser pelo menos 6 horas depois de agora (horário de São Paulo).";

/** Verdadeiro se o início é hoje e está a menos de 6 horas. Só antecipa o aviso: quem decide é o servidor. */
export function semAntecedencia(data: string, horaInicio: string) {
  if (!horaInicio || data !== hoje()) return false;
  const agora = new Intl.DateTimeFormat("en-GB", { timeZone: "America/Sao_Paulo", hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" })
    .format(new Date());
  const segundos = (hora: string) => hora.split(":").reduce((total, parte, i) => total + Number(parte) * [3600, 60, 1][i], 0);
  return segundos(horaInicio) < segundos(agora) + 6 * 3600;
}

/** "2026-12-10T12:00:00" (hora local, sem fuso) -> "10/12 às 12:00". */
export function prazoBr(local: string) {
  const [data, hora = ""] = local.split("T");
  const [, mes, dia] = data.split("-");
  return `${dia}/${mes} às ${hora.slice(0, 5)}`;
}

/** Instante UTC da API -> "dd/MM/yyyy HH:mm" no fuso de São Paulo. */
export function instanteBr(iso: string) {
  return new Intl.DateTimeFormat("pt-BR", { timeZone: "America/Sao_Paulo", dateStyle: "short", timeStyle: "short" }).format(new Date(iso)).replace(",", "");
}

/** Verdadeiro se faltam 2h ou menos para o início (horário de São Paulo). Só antecipa: quem decide é o servidor. */
export function prazoCancelamentoEncerrado(data: string, horaInicio: string) {
  const [a, m, d] = data.split("-").map(Number);
  const [h, min] = horaInicio.split(":").map(Number);
  // Compara como "relógio de parede" de SP, em UTC fictício, para não depender do fuso do navegador.
  const parede = (x: Date) => {
    const p = Object.fromEntries(
      new Intl.DateTimeFormat("en-GB", { timeZone: "America/Sao_Paulo", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" })
        .formatToParts(x).map((t) => [t.type, Number(t.value)]),
    );
    return Date.UTC(p.year, p.month - 1, p.day, p.hour, p.minute, p.second);
  };
  return Date.UTC(a, m - 1, d, h, min) - parede(new Date()) <= 2 * 3600 * 1000;
}
