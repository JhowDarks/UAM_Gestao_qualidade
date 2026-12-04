"use client";

import Link from "next/link";
import { useSessao } from "@/components/Sessao";

export default function Inicio() {
  const { usuario, carregando } = useSessao();
  if (carregando) return <p>Carregando…</p>;

  return (
    <>
      <h1>Reservas de Salas</h1>
      {usuario ? (
        <p>
          Bem-vindo, {usuario.nome}. Seu perfil é {usuario.perfil}.
        </p>
      ) : (
        <p>
          <Link href="/login">Entre</Link> ou <Link href="/cadastro">solicite seu cadastro</Link>.
        </p>
      )}
    </>
  );
}
