"use client";

import Link from "next/link";
import { useState } from "react";
import { api, mensagemDe } from "@/lib/api";

export default function RecuperarSenha() {
  const [erro, setErro] = useState("");
  const [mensagem, setMensagem] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dados = Object.fromEntries(new FormData(evento.currentTarget));
    setErro("");
    setEnviando(true);
    try {
      const resposta = await api<{ mensagem: string }>("/auth/recuperar-senha", { method: "POST", body: dados });
      setMensagem(resposta.mensagem);
    } catch (e) {
      setErro(mensagemDe(e));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <div className="painel estreito">
      <h1>Recuperar senha</h1>
      {/* A região existe antes da resposta para o leitor de tela anunciar a mensagem. */}
      <div role="status">{mensagem && <p className="sucesso">{mensagem}</p>}</div>
      {!mensagem && (
        <form className="coluna" onSubmit={enviar}>
          <label>
            E-mail
            <input name="email" type="email" required maxLength={254} autoComplete="email" />
          </label>
          {erro && <p className="erro" role="alert">{erro}</p>}
          <button disabled={enviando}>{enviando ? "Enviando…" : "Pedir nova senha"}</button>
        </form>
      )}
      <p className="apos-formulario">
        <Link href="/login">Voltar ao login</Link>
      </p>
    </div>
  );
}
