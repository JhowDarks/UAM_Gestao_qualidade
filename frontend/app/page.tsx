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
            {(usuario.perfil === "ALUNO" || usuario.perfil === "PROFESSOR") && (
              <>
                <Atalho href="/reservas-disponiveis" titulo="Reservas disponíveis" descricao="Veja as atividades com vagas e inscreva-se." />
                <Atalho href="/inscricoes" titulo="Minhas inscrições" descricao="Acompanhe e cancele suas inscrições." />
              </>
            )}
            {usuario.perfil === "PROFESSOR" && (
              <>
                <Atalho href="/reservas" titulo="Minhas reservas" descricao="Crie, altere e cancele suas reservas." />
                <Atalho href="/disponibilidade" titulo="Disponibilidade" descricao="Encontre salas livres por data e horário." />
              </>
            )}
            {(usuario.perfil === "PROFESSOR" || usuario.perfil === "ADMIN") && (
              <Atalho href="/agenda" titulo="Agenda" descricao="Veja os horários ocupados de uma sala." />
            )}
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
