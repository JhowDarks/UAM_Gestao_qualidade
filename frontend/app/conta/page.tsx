"use client";

import { useId, useState } from "react";
import { Confirmacao } from "@/components/Confirmacao";
import { ResumoExclusao, useContagemExclusao } from "@/components/Exclusao";
import { RequerPerfil, useSessao } from "@/components/Sessao";
import { api, mensagemDe } from "@/lib/api";

export default function Pagina() {
  return (
    <RequerPerfil perfis={["ALUNO", "PROFESSOR"]}>
      <MinhaConta />
    </RequerPerfil>
  );
}

function MinhaConta() {
  const { usuario } = useSessao();
  const [excluindo, setExcluindo] = useState(false);

  return (
    <>
      <div className="titulo">
        <h1>Minha conta</h1>
      </div>
      <div className="painel">
        <p className="quebra">
          {usuario?.nome}
          <br />
          {usuario?.email}
          <br />
          Perfil: {usuario?.perfil}
        </p>
        <button id="excluir-conta" className="perigo" onClick={() => setExcluindo(true)}>
          Excluir minha conta
        </button>
      </div>
      {excluindo && <ExclusaoPropria fechar={() => setExcluindo(false)} />}
    </>
  );
}

function ExclusaoPropria({ fechar }: { fechar: () => void }) {
  const { contaExcluida } = useSessao();
  const { contagem, erro: erroContagem } = useContagemExclusao("/conta/exclusao");
  const formulario = useId();
  const [erro, setErro] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function excluir(evento: React.FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando || !contagem) return;
    const dados = Object.fromEntries(new FormData(evento.currentTarget));
    setErro("");
    setEnviando(true);
    try {
      await api("/conta/excluir", { method: "POST", body: dados });
      contaExcluida();
    } catch (e) {
      setErro(mensagemDe(e));
      setEnviando(false);
    }
  }

  return (
    <Confirmacao
      titulo="Excluir minha conta?"
      confirmar={enviando ? "Excluindo…" : "Excluir minha conta"}
      formulario={formulario}
      foco="excluir-conta"
      bloqueado={!contagem}
      ocupado={enviando}
      erro={erro}
      cancelar={fechar}
    >
      <p>Você perderá o acesso ao sistema. Esta ação é irreversível.</p>
      <ResumoExclusao contagem={contagem} erro={erroContagem} />
      <form id={formulario} className="coluna" onSubmit={excluir} onChange={() => setErro("")}>
        <label>
          Senha atual
          <input name="senha" type="password" required maxLength={128} autoComplete="current-password" />
        </label>
        {erro && <p className="erro" role="alert">{erro}</p>}
      </form>
    </Confirmacao>
  );
}
