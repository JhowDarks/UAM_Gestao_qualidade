"use client";

import Link from "next/link";
import { Carregando } from "@/components/Estados";
import { useSessao } from "@/components/Sessao";

export default function Inicio() {
  const { usuario, carregando } = useSessao();
  if (carregando) return <Carregando />;

  return (
    <>
      <div className="titulo">
        <h1>Reservas de Salas</h1>
      </div>
      {usuario ? (
        <>
          <p>
            Bem-vindo, {usuario.nome}. Seu perfil é {usuario.perfil}.
          </p>
          <ul className="atalhos">
            <Atalho href="/salas" titulo="Salas" descricao="Consulte os espaços e suas características." />
            {usuario.perfil === "ADMIN" && (
              <>
                <Atalho href="/solicitacoes" titulo="Solicitações" descricao="Analise os pedidos de perfil." />
                <Atalho href="/usuarios" titulo="Usuários" descricao="Gerencie contas, perfis e status." />
              </>
            )}
          </ul>
        </>
      ) : (
        <p className="painel">
          <Link href="/login">Entre</Link> ou <Link href="/cadastro">solicite seu cadastro</Link>.
        </p>
      )}
    </>
  );
}

function Atalho({ href, titulo, descricao }: { href: string; titulo: string; descricao: string }) {
  return (
    <li>
      <Link href={href} className="painel">
        <strong>{titulo}</strong>
        {descricao}
      </Link>
    </li>
  );
}
