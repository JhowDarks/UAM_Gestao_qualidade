"use client";

import Link from "next/link";
import { useState } from "react";
import { api, mensagemDe } from "@/lib/api";

export default function Cadastro() {
  const [erro, setErro] = useState("");
  const [concluido, setConcluido] = useState(false);
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dados = Object.fromEntries(new FormData(evento.currentTarget));
    setErro("");
    setEnviando(true);
    try {
      await api("/auth/registro", { method: "POST", body: dados });
      setConcluido(true);
    } catch (e) {
      setErro(mensagemDe(e));
    } finally {
      setEnviando(false);
    }
  }

  if (concluido)
    return (
      <div className="painel estreito">
        <h1>Cadastro enviado</h1>
        <p className="sucesso" role="status">Aguarde a aprovação do administrador para entrar.</p>
        <Link href="/login">Ir para o login</Link>
      </div>
    );

  return (
    <div className="painel estreito">
      <h1>Cadastro</h1>
      <form className="coluna" onSubmit={enviar}>
        <label>
          Nome
          <input name="nome" required maxLength={150} autoComplete="name" />
        </label>
        <label>
          E-mail
          <input name="email" type="email" required maxLength={254} autoComplete="email" />
        </label>
        <label>
          Senha (mínimo de 8 caracteres)
          <input name="senha" type="password" required minLength={8} maxLength={128} autoComplete="new-password" />
        </label>
        <label>
          Perfil desejado
          <select name="perfil" defaultValue="ALUNO">
            <option value="ALUNO">Aluno</option>
            <option value="PROFESSOR">Professor</option>
          </select>
        </label>
        {erro && <p className="erro" role="alert">{erro}</p>}
        <button disabled={enviando}>{enviando ? "Enviando…" : "Cadastrar"}</button>
      </form>
    </div>
  );
}
