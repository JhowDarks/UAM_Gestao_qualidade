"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { useSessao } from "@/components/Sessao";
import { api, mensagemDe, type Usuario } from "@/lib/api";

export default function Login() {
  const router = useRouter();
  const { entrar, encerrada, excluida, avisoExclusaoVisto } = useSessao();
  const [avisarExclusao] = useState(excluida); // vale só para esta visita
  useEffect(() => avisoExclusaoVisto(), [avisoExclusaoVisto]);
  const [erro, setErro] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dados = Object.fromEntries(new FormData(evento.currentTarget));
    setErro("");
    setEnviando(true);
    try {
      const { token, usuario } = await api<{ token: string; usuario: Usuario }>("/auth/login", {
        method: "POST",
        body: dados,
      });
      entrar(token, usuario);
      router.push("/");
    } catch (e) {
      setErro(mensagemDe(e));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <div className="painel estreito">
      <h1>Entrar</h1>
      {encerrada && <p className="aviso" role="status">Sua sessão foi encerrada. Entre novamente para continuar.</p>}
      {avisarExclusao && <p className="sucesso" role="status">Sua conta foi excluída.</p>}
      <form className="coluna" onSubmit={enviar}>
        <label>
          E-mail
          <input name="email" type="email" required autoComplete="username" />
        </label>
        <label>
          Senha
          <input name="senha" type="password" required autoComplete="current-password" />
        </label>
        {erro && <p className="erro" role="alert">{erro}</p>}
        <button disabled={enviando}>{enviando ? "Entrando…" : "Entrar"}</button>
      </form>
      <p className="apos-formulario">
        <Link href="/recuperar-senha">Esqueci minha senha</Link>
      </p>
    </div>
  );
}
