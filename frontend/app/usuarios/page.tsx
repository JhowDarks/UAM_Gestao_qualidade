"use client";

import { useEffect, useState } from "react";
import { SomenteAdmin, useSessao } from "@/components/Sessao";
import { api, ApiError, mensagemDe, type Usuario } from "@/lib/api";

export default function Pagina() {
  return (
    <SomenteAdmin>
      <Usuarios />
    </SomenteAdmin>
  );
}

function Usuarios() {
  const [filtro, setFiltro] = useState({ busca: "", perfil: "", status: "" });
  const [lista, setLista] = useState<Usuario[]>([]);
  const [edicao, setEdicao] = useState<Usuario | null>(null);
  const [erro, setErro] = useState("");
  const [conflito, setConflito] = useState(""); // aviso de edição sobre dados desatualizados
  const [versao, setVersao] = useState(0); // incrementar recarrega a lista com o filtro atual

  useEffect(() => {
    let atual = true; // false quando o filtro muda: a resposta antiga é descartada
    const query = new URLSearchParams(Object.entries(filtro).filter(([, valor]) => valor));
    api<Usuario[]>(`/usuarios?${query}`).then(
      (usuarios) => {
        if (!atual) return;
        setLista(usuarios);
        setErro("");
      },
      (e) => {
        if (!atual) return;
        setLista([]);
        setErro(mensagemDe(e));
      },
    );
    return () => {
      atual = false;
    };
  }, [filtro, versao]);

  return (
    <>
      <h1>Usuários</h1>
      <div className="filtros">
        <input
          aria-label="Buscar"
          placeholder="Nome ou e-mail"
          value={filtro.busca}
          onChange={(e) => setFiltro({ ...filtro, busca: e.target.value })}
        />
        <select aria-label="Perfil" value={filtro.perfil} onChange={(e) => setFiltro({ ...filtro, perfil: e.target.value })}>
          <option value="">Todos os perfis</option>
          <option value="ADMIN">ADMIN</option>
          <option value="PROFESSOR">PROFESSOR</option>
          <option value="ALUNO">ALUNO</option>
          <option value="PENDENTE">PENDENTE</option>
        </select>
        <select aria-label="Status" value={filtro.status} onChange={(e) => setFiltro({ ...filtro, status: e.target.value })}>
          <option value="">Todos os status</option>
          <option value="ATIVO">ATIVO</option>
          <option value="INATIVO">INATIVO</option>
        </select>
      </div>
      {erro && <p className="erro" role="alert">{erro}</p>}
      {edicao && (
        <Edicao
          key={`${edicao.id}-${edicao.atualizadoEm}`} // dados novos reiniciam o formulário
          usuario={edicao}
          aviso={conflito}
          fechar={() => setEdicao(null)}
          recarregar={() => setVersao((v) => v + 1)}
          desatualizado={(novo, mensagem) => {
            setConflito(mensagem);
            setEdicao(novo);
          }}
          salvo={() => {
            setEdicao(null);
            setVersao((v) => v + 1);
          }}
        />
      )}
      <div className="tabela">
        <table>
          <thead>
            <tr>
              <th>Nome</th>
              <th>E-mail</th>
              <th>Perfil</th>
              <th>Status</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {lista.map((u) => (
              <tr key={u.id}>
                <td>{u.nome}</td>
                <td>{u.email}</td>
                <td>{u.perfil}</td>
                <td>{u.status}</td>
                <td>
                  <button
                    onClick={() => {
                      setConflito("");
                      setEdicao(u);
                    }}
                  >
                    Editar
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!erro && lista.length === 0 && <p>Nenhum usuário.</p>}
    </>
  );
}

interface PropsEdicao {
  usuario: Usuario;
  aviso: string;
  fechar: () => void;
  salvo: () => void;
  recarregar: () => void;
  desatualizado: (novo: Usuario, mensagem: string) => void;
}

function Edicao({ usuario, aviso, fechar, salvo, recarregar, desatualizado }: PropsEdicao) {
  const { usuario: eu } = useSessao();
  const [form, setForm] = useState(usuario);
  const [erro, setErro] = useState(aviso);
  const proprio = eu?.id === usuario.id;

  async function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    setErro("");
    try {
      const { nome, email, perfil, status, atualizadoEm } = form;
      await api(`/usuarios/${usuario.id}`, { method: "PUT", body: { nome, email, perfil, status, atualizadoEm } });
      salvo();
    } catch (e) {
      setErro(mensagemDe(e));
      if (!(e instanceof ApiError) || e.status !== 409) return;
      recarregar();
      // 409 também é "e-mail já cadastrado": só troca o formulário se o registro mudou de fato.
      // Se a consulta falhar, mantém o formulário e a mensagem já exibida.
      const novo = await api<Usuario>(`/usuarios/${usuario.id}`).catch(() => null);
      if (novo && novo.atualizadoEm !== usuario.atualizadoEm) desatualizado(
          novo,
          "O usuário foi alterado por outra pessoa. Os dados foram recarregados e o que você digitou foi descartado. Revise e salve novamente.",
        );
    }
  }

  return (
    <form
      className="coluna"
      onSubmit={enviar}
      // Erro do envio anterior some ao alterar um campo ou quando o navegador bloqueia o novo envio.
      onChange={() => setErro("")}
      onInvalid={() => setErro("")}
    >
      <h2>Editar {usuario.nome}</h2>
      <label>
        Nome
        <input required maxLength={150} value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
      </label>
      <label>
        E-mail
        <input type="email" required maxLength={254} value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />
      </label>
      <label>
        Perfil
        <select
          value={form.perfil}
          disabled={proprio || usuario.perfil === "PENDENTE"}
          onChange={(e) => setForm({ ...form, perfil: e.target.value as Usuario["perfil"] })}
        >
          {usuario.perfil === "PENDENTE" && <option value="PENDENTE">PENDENTE</option>}
          <option value="ADMIN">ADMIN</option>
          <option value="PROFESSOR">PROFESSOR</option>
          <option value="ALUNO">ALUNO</option>
        </select>
      </label>
      <label>
        Status
        <select
          value={form.status}
          disabled={proprio}
          onChange={(e) => setForm({ ...form, status: e.target.value as Usuario["status"] })}
        >
          <option value="ATIVO">ATIVO</option>
          <option value="INATIVO">INATIVO</option>
        </select>
      </label>
      {erro && <p className="erro" role="alert">{erro}</p>}
      <div className="filtros">
        <button>Salvar</button>
        <button type="button" onClick={fechar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}
