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
