"use client";

import { useEffect, useRef, useState } from "react";
import { AvisoInscritos, Confirmacao } from "@/components/Confirmacao";
import { Carregando, Selo } from "@/components/Estados";
import { ResumoExclusao, useContagemExclusao } from "@/components/Exclusao";
import { DefinirSenha, PedidosSenha, type Alvo } from "@/components/Senhas";
import { SomenteAdmin, useSessao } from "@/components/Sessao";
import { api, ApiError, mensagemDe, type Desativacao, type Exclusao, type Usuario } from "@/lib/api";

export default function Pagina() {
  return (
    <SomenteAdmin>
      <Usuarios />
    </SomenteAdmin>
  );
}

// Alvos para devolver o foco.
const focoEditar = (id: number) => `editar-usuario-${id}`;
const focoExcluir = (id: number) => `excluir-usuario-${id}`;

function focar(id: string) {
  // Se o botão sumiu (ex.: o usuário saiu do filtro), o foco vai para o título.
  (document.getElementById(id) ?? document.getElementById("titulo-usuarios"))?.focus();
}

function Usuarios() {
  const { usuario: eu } = useSessao();
  const [senha, setSenha] = useState<Alvo | null>(null); // diálogo "Definir nova senha"
  const [exclusao, setExclusao] = useState<Usuario | null>(null);
  const [filtro, setFiltro] = useState({ busca: "", perfil: "", status: "" });
  const [lista, setLista] = useState<Usuario[] | null>(null) /* null: primeira carga */;
  const [edicao, setEdicao] = useState<Usuario | null>(null);
  const [erro, setErro] = useState(""); // falha de um salvamento cujo formulário já não está aberto
  const [sucesso, setSucesso] = useState("");
  const [erroLista, setErroLista] = useState("");
  const [conflito, setConflito] = useState(""); // aviso de edição sobre dados desatualizados
  const [versao, setVersao] = useState(0); // incrementar recarrega a lista com o filtro atual
  const focoPendente = useRef<string | null>(null); // aplicado quando a lista recarregada chega

  useEffect(() => {
    const alvo = focoPendente.current;
    if (!alvo) return;
    focoPendente.current = null;
    // Não tira o foco de quem já seguiu para outro campo.
    const atual = document.activeElement;
    if (!atual || atual === document.body || atual.id === alvo) focar(alvo);
  }, [lista]);

  // O alvo do foco some com a ação. O efeito roda depois da atualização da tela, já sem o diálogo
  // (com ele aberto, o resto da página não aceita foco).
  const [focoAposFechar, focarDepois] = useState<{ id: string } | null>(null); // objeto: repetir o id foca de novo
  useEffect(() => {
    if (focoAposFechar) focar(focoAposFechar.id);
  }, [focoAposFechar]);

  // Exclusão recusada porque a conta mudou: se a linha sumir, o botão que abriu o diálogo some junto.
  const exclusaoRecusada = useRef<number | null>(null);
  useEffect(() => {
    const id = exclusaoRecusada.current;
    if (id === null || exclusao || lista?.some((u) => u.id === id)) return;
    exclusaoRecusada.current = null;
    // Depois de o diálogo fechar. Não tira o foco de quem já o tem.
    setTimeout(() => {
      if (!document.activeElement || document.activeElement === document.body) focar("titulo-usuarios");
    });
  }, [lista, exclusao]);

  useEffect(() => {
    let atual = true; // false quando o filtro muda: a resposta antiga é descartada
    const query = new URLSearchParams(Object.entries(filtro).filter(([, valor]) => valor));
    api<Usuario[]>(`/usuarios?${query}`).then(
      (usuarios) => {
        if (!atual) return;
        setLista(usuarios);
        setErroLista("");
      },
      (e) => {
        if (!atual) return;
        setLista([]);
        setErroLista(mensagemDe(e));
      },
    );
    return () => {
      atual = false;
    };
  }, [filtro, versao]);

  // A mensagem de uma ação anterior não vale para o novo resultado.
  function filtrar(novo: typeof filtro) {
    setErro("");
    setSucesso("");
    setFiltro(novo);
  }

  function limparMensagens() {
    setErro("");
    setSucesso("");
  }

  return (
    <>
      <div className="titulo">
        <h1 id="titulo-usuarios" tabIndex={-1}>
          Usuários
        </h1>
      </div>
      {sucesso && <p className="sucesso" role="status">{sucesso}</p>}
      {erro && <p className="erro" role="alert">{erro}</p>}
      <PedidosSenha
        versao={versao}
        definir={(alvo) => {
          limparMensagens();
          setSenha(alvo);
        }}
      />
      {senha && (
        <DefinirSenha
          alvo={senha}
          fechar={() => setSenha(null)}
          salvo={() => {
            setSenha(null);
            setSucesso(`Nova senha definida para ${senha.nome}. Informe a senha à pessoa por fora do sistema.`);
            setVersao((v) => v + 1);
            focarDepois({ id: senha.foco === "senha-edicao" ? senha.foco : "titulo-pedidos" });
          }}
          desatualizado={() => setVersao((v) => v + 1)}
        />
      )}
      {exclusao && (
        <ExclusaoUsuario
          usuario={exclusao}
          fechar={() => setExclusao(null)}
          desatualizado={() => {
            exclusaoRecusada.current = exclusao.id;
            setVersao((v) => v + 1);
          }}
          excluido={(feito) => {
            exclusaoRecusada.current = null;
            setExclusao(null);
            setEdicao((atual) => (atual?.id === exclusao.id ? null : atual));
            const partes = [
              feito.reservasCanceladas && `Reservas canceladas: ${feito.reservasCanceladas}.`,
              feito.inscritosAvisados && `Inscritos avisados: ${feito.inscritosAvisados}.`,
              feito.inscricoesCanceladas && `Inscrições canceladas: ${feito.inscricoesCanceladas}.`,
            ].filter(Boolean);
            setSucesso([`${exclusao.nome} foi excluído.`, ...partes].join(" "));
            setVersao((v) => v + 1);
            focarDepois({ id: "titulo-usuarios" });
          }}
        />
      )}
      <h2 className="so-leitor">Lista de usuários</h2>
      <div className="painel filtros">
        <label>
          Buscar
          <input
            type="search"
            aria-label="Buscar"
            placeholder="Nome ou e-mail"
            value={filtro.busca}
            onChange={(e) => filtrar({ ...filtro, busca: e.target.value })}
          />
        </label>
        <label>
          Perfil
          <select aria-label="Perfil" value={filtro.perfil} onChange={(e) => filtrar({ ...filtro, perfil: e.target.value })}>
            <option value="">Todos os perfis</option>
            <option value="ADMIN">ADMIN</option>
            <option value="PROFESSOR">PROFESSOR</option>
            <option value="ALUNO">ALUNO</option>
            <option value="PENDENTE">PENDENTE</option>
          </select>
        </label>
        <label>
          Status
          <select aria-label="Status" value={filtro.status} onChange={(e) => filtrar({ ...filtro, status: e.target.value })}>
            <option value="">Todos os status</option>
            <option value="ATIVO">ATIVO</option>
            <option value="INATIVO">INATIVO</option>
          </select>
        </label>
      </div>
      {erroLista && <p className="erro" role="alert">{erroLista}</p>}
      {edicao && (
        <Edicao
          key={`${edicao.id}-${edicao.atualizadoEm}`} // dados novos reiniciam o formulário
          usuario={edicao}
          aviso={conflito}
          fechar={() => {
            setEdicao(null);
            focar(focoEditar(edicao.id));
          }}
          recarregar={() => setVersao((v) => v + 1)}
          desatualizado={(novo, mensagem) => {
            // Se a pessoa já abriu outro formulário, ele não é substituído.
            setEdicao((atual) => {
              if (atual?.id !== novo.id) return atual;
              setConflito(mensagem);
              return novo;
            });
          }}
          falhouFechado={setErro}
          definirSenha={() => {
            limparMensagens();
            setSenha({ id: edicao.id, nome: edicao.nome, foco: "senha-edicao" });
          }}
          excluida={(mensagem) => {
            setEdicao((atual) => (atual?.id === edicao.id ? null : atual));
            setErro(`${edicao.nome}: ${mensagem}`);
            focarDepois({ id: "titulo-usuarios" });
          }}
          salvo={(canceladas, inscricoes) => {
            setSucesso(
              `Usuário atualizado.${canceladas ? ` ${canceladas === 1 ? "1 reserva futura cancelada" : `${canceladas} reservas futuras canceladas`}.` : ""}` +
                (inscricoes ? ` ${inscricoes === 1 ? "1 inscrição cancelada" : `${inscricoes} inscrições canceladas`}.` : ""),
            );
            // Fecha o formulário somente se ele ainda for o deste usuário.
            setEdicao((atual) => (atual?.id === edicao.id ? null : atual));
            focoPendente.current = focoEditar(edicao.id);
            setVersao((v) => v + 1);
          }}
        />
      )}
      {lista === null && <Carregando />}
      <div className="tabela" hidden={!lista?.length}>
        <table className="cartoes">
          <thead>
            <tr>
              <th>Nome</th>
              <th>E-mail</th>
              <th>Perfil</th>
              <th>Status</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {lista?.map((u) => (
              <tr key={u.id}>
                <td className="livre" data-rotulo="Nome">{u.nome}</td>
                <td className="livre" data-rotulo="E-mail">{u.email}</td>
                <td data-rotulo="Perfil">{u.perfil}</td>
                <td data-rotulo="Status">
                  <Selo valor={u.status} />
                </td>
                <td>
                  <div className="acoes">
                    <button
                      id={focoEditar(u.id)}
                      className="secundario"
                      aria-label={`Editar ${u.nome}`}
                      onClick={() => {
                        setConflito("");
                        setErro("");
                        setSucesso("");
                        setEdicao(u);
                      }}
                    >
                      Editar
                    </button>
                    {u.id !== eu?.id && (
                      <button
                        id={focoExcluir(u.id)}
                        className="perigo"
                        aria-label={`Excluir usuário ${u.nome}`}
                        onClick={() => {
                          limparMensagens();
                          exclusaoRecusada.current = null;
                          setExclusao(u);
                        }}
                      >
                        Excluir usuário
                      </button>
                    )}
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!erroLista && lista?.length === 0 && <p className="vazio">Nenhum usuário.</p>}
    </>
  );
}

interface PropsEdicao {
  usuario: Usuario;
  aviso: string;
  fechar: () => void;
  salvo: (reservasCanceladas: number, inscricoesCanceladas: number) => void;
  /** Falha do envio quando o formulário já foi fechado ou trocado. */
  falhouFechado: (mensagem: string) => void;
  recarregar: () => void;
  desatualizado: (novo: Usuario, mensagem: string) => void;
  definirSenha: () => void;
  /** A conta foi excluída enquanto era editada. */
  excluida: (mensagem: string) => void;
}

function Edicao({ usuario, aviso, fechar, salvo, falhouFechado, recarregar, desatualizado, definirSenha, excluida }: PropsEdicao) {
  const { usuario: eu } = useSessao();
  const [form, setForm] = useState(usuario);
  const [erro, setErro] = useState(aviso);
  const proprio = eu?.id === usuario.id;
  const [enviando, setEnviando] = useState(false);
  const [confirmando, setConfirmando] = useState<Desativacao | null>(null); // o que a mudança cancelará
  const montado = useRef(true);
  useEffect(() => {
    montado.current = true;
    return () => {
      montado.current = false;
    };
  }, []);

  /** Inativar ou mudar o perfil de um professor cancela as reservas futuras dele: confirma antes. */
  async function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    setErro("");
    setEnviando(true);
    const perdeReservas =
      usuario.perfil === "PROFESSOR" && (form.perfil !== "PROFESSOR" || (usuario.status === "ATIVO" && form.status === "INATIVO"));
    if (perdeReservas) {
      try {
        const contagem = await api<Desativacao>(`/usuarios/${usuario.id}/desativacao`);
        if (!montado.current) return;
        if (contagem.reservasFuturas > 0) {
          setConfirmando(contagem);
          return;
        }
      } catch (e) {
        setErro(mensagemDe(e));
        setEnviando(false);
        return;
      }
    }
    await salvar();
  }

  function desistir() {
    setConfirmando(null);
    setEnviando(false);
  }

  async function salvar() {
    try {
      const { nome, email, perfil, status, atualizadoEm } = form;
      const resposta = await api<{ reservasCanceladas?: number; inscricoesCanceladas?: number }>(`/usuarios/${usuario.id}`, {
        method: "PUT",
        body: { nome, email, perfil, status, atualizadoEm },
      });
      salvo(resposta.reservasCanceladas ?? 0, resposta.inscricoesCanceladas ?? 0);
    } catch (e) {
      if (!montado.current) falhouFechado(`${form.nome.trim()} não foi salvo. ${mensagemDe(e)}`);
      setErro(mensagemDe(e));
      setEnviando(false);
      if (!(e instanceof ApiError) || e.status !== 409) return;
      recarregar();
      // 409 também é "e-mail já cadastrado": só troca o formulário se o registro mudou de fato.
      // Se a consulta falhar, mantém o formulário e a mensagem já exibida.
      const novo = await api<Usuario>(`/usuarios/${usuario.id}`).catch(() => null);
      if (novo?.status === "EXCLUIDO") excluida(mensagemDe(e));
      else if (novo && novo.atualizadoEm !== usuario.atualizadoEm) desatualizado(
          novo,
          "O usuário foi alterado por outra pessoa. Os dados foram recarregados e o que você digitou foi descartado. Revise e salve novamente.",
        );
    }
  }

  return (
    <form
      className="painel coluna"
      onSubmit={enviar}
      // Erro do envio anterior some ao alterar um campo ou quando o navegador bloqueia o novo envio.
      onChange={() => setErro("")}
      onInvalid={() => setErro("")}
    >
      <h2>Editar {usuario.nome}</h2>
      {confirmando !== null && (
        <Confirmacao
          titulo={`Salvar alterações de ${usuario.nome}?`}
          confirmar="Salvar e cancelar reservas"
          foco="salvar-usuario"
          cancelar={desistir}
          aoConfirmar={() => {
            setConfirmando(null);
            salvar();
          }}
        >
          <p>
            {confirmando.reservasFuturas === 1 ? "1 reserva futura deste professor será cancelada." : `${confirmando.reservasFuturas} reservas futuras deste professor serão canceladas.`}{" "}
            Reservas em andamento e passadas permanecem. O cancelamento não pode ser desfeito.
          </p>
          <AvisoInscritos inscritos={confirmando.inscritosAtivos ?? 0} />
        </Confirmacao>
      )}
      <label>
        Nome
        <input autoFocus required maxLength={150} value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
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
      <div className="acoes">
        <button id="salvar-usuario" disabled={enviando}>{enviando ? "Salvando…" : "Salvar"}</button>
        <button type="button" className="secundario" onClick={fechar}>
          Cancelar
        </button>
        <button id="senha-edicao" type="button" className="secundario" onClick={definirSenha}>
          Definir nova senha
        </button>
      </div>
    </form>
  );
}

function ExclusaoUsuario({
  usuario,
  fechar,
  excluido,
  desatualizado,
}: {
  usuario: Usuario;
  fechar: () => void;
  excluido: (feito: Exclusao) => void;
  desatualizado: () => void;
}) {
  const { contagem, erro: erroContagem } = useContagemExclusao(`/usuarios/${usuario.id}/exclusao`);
  const [erro, setErro] = useState("");
  const [enviando, setEnviando] = useState(false);

  async function excluir() {
    setErro("");
    setEnviando(true);
    try {
      excluido(await api<Exclusao>(`/usuarios/${usuario.id}`, { method: "DELETE" }));
    } catch (e) {
      setErro(mensagemDe(e));
      setEnviando(false);
      desatualizado();
    }
  }

  return (
    <Confirmacao
      titulo={`Excluir o usuário ${usuario.nome}?`}
      confirmar={enviando ? "Excluindo…" : "Excluir usuário"}
      foco={focoExcluir(usuario.id)}
      bloqueado={!contagem}
      ocupado={enviando}
      erro={erro}
      cancelar={fechar}
      aoConfirmar={excluir}
    >
      <p className="quebra">{usuario.email} perderá o acesso ao sistema. Esta ação é irreversível.</p>
      <ResumoExclusao contagem={contagem} erro={erroContagem} />
      {erro && <p className="erro" role="alert">{erro}</p>}
    </Confirmacao>
  );
}
