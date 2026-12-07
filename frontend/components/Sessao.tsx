"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { Carregando } from "@/components/Estados";
import { Sino } from "@/components/Notificacoes";
import { api, apagarToken, lerToken, mensagemDe, salvarToken, SESSAO_ENCERRADA, type Perfil, type Usuario } from "@/lib/api";

interface Sessao {
  usuario: Usuario | null;
  carregando: boolean;
  /** A API recusou o token: o login explica por que o usuário foi parar lá. */
  encerrada: boolean;
  /** O próprio usuário acabou de excluir a conta: o login confirma. */
  excluida: boolean;
  contaExcluida: () => void;
  /** O login já exibiu a confirmação: ela não se repete. */
  avisoExclusaoVisto: () => void;
  entrar: (token: string, usuario: Usuario) => void;
  sair: () => void;
}

const SessaoContext = createContext<Sessao | null>(null);

export function useSessao() {
  const sessao = useContext(SessaoContext);
  if (!sessao) throw new Error("useSessao fora do SessaoProvider");
  return sessao;
}

export function SessaoProvider({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const caminho = usePathname();
  const [usuario, setUsuario] = useState<Usuario | null>(null);
  const [carregando, setCarregando] = useState(true);

  const [encerrada, setEncerrada] = useState(false);
  const [excluida, setExcluida] = useState(false);
  const [falha, setFalha] = useState(""); // não foi possível confirmar a sessão salva

  useEffect(() => {
    const encerrar = () => {
      setUsuario(null);
      setEncerrada(true);
    };
    window.addEventListener(SESSAO_ENCERRADA, encerrar);
    // Falhas que não são 401 (rede, 5xx) mantêm o token: recarregar a página retoma a sessão.
    const carregar = lerToken()
      ? api<Usuario>("/auth/me")
          .then(setUsuario)
          .catch((e) => {
            if (lerToken()) setFalha(mensagemDe(e)); // sem token: foi 401, já tratado
          })
      : Promise.resolve();
    carregar.finally(() => setCarregando(false));
    return () => window.removeEventListener(SESSAO_ENCERRADA, encerrar);
  }, []);

  const entrar = useCallback((token: string, novo: Usuario) => {
    salvarToken(token);
    setUsuario(novo);
    setEncerrada(false);
    setExcluida(false);
  }, []);

  const sair = useCallback(() => {
    apagarToken();
    setUsuario(null);
    setEncerrada(false);
    setExcluida(false);
    router.push("/login");
  }, [router]);

  const contaExcluida = useCallback(() => {
    apagarToken();
    setUsuario(null);
    setEncerrada(false);
    setExcluida(true);
    router.replace("/login");
  }, [router]);

  const avisoExclusaoVisto = useCallback(() => setExcluida(false), []);

  return (
    <SessaoContext.Provider
      value={{ usuario, carregando, encerrada, excluida, contaExcluida, avisoExclusaoVisto, entrar, sair }}
    >
      <a className="pular" href="#conteudo">
        Pular para o conteúdo
      </a>
      <header>
        <nav aria-label="Principal">
          <Link href="/" className="marca" aria-current={caminho === "/" ? "page" : undefined}>Reservas de Salas</Link>
          {usuario && <Link href="/salas" aria-current={caminho === "/salas" ? "page" : undefined}>Salas</Link>}
          {usuario?.perfil === "PROFESSOR" && (
            <>
              <Link href="/reservas" aria-current={caminho === "/reservas" ? "page" : undefined}>Minhas reservas</Link>
              <Link href="/disponibilidade" aria-current={caminho === "/disponibilidade" ? "page" : undefined}>Disponibilidade</Link>
            </>
          )}
          {(usuario?.perfil === "ALUNO" || usuario?.perfil === "PROFESSOR") && (
            <>
              <Link href="/reservas-disponiveis" aria-current={caminho === "/reservas-disponiveis" ? "page" : undefined}>Reservas disponíveis</Link>
              <Link href="/inscricoes" aria-current={caminho === "/inscricoes" ? "page" : undefined}>Minhas inscrições</Link>
              <Link href="/conta" aria-current={caminho === "/conta" ? "page" : undefined}>Minha conta</Link>
            </>
          )}
          {(usuario?.perfil === "PROFESSOR" || usuario?.perfil === "ADMIN") && (
            <Link href="/agenda" aria-current={caminho === "/agenda" ? "page" : undefined}>Agenda</Link>
          )}
          {usuario?.perfil === "ADMIN" && (
            <>
              <Link href="/solicitacoes" aria-current={caminho === "/solicitacoes" ? "page" : undefined}>Solicitações</Link>
              <Link href="/usuarios" aria-current={caminho === "/usuarios" ? "page" : undefined}>Usuários</Link>
            </>
          )}
          <span className="espaco" />
          {usuario ? (
            <>
              <Sino />
              <span className="quem">
                {usuario.nome} ({usuario.perfil})
              </span>
              <button className="secundario" onClick={sair}>
                Sair
              </button>
            </>
          ) : (
            !carregando &&
            !falha && (
              <>
                <Link href="/login" aria-current={caminho === "/login" ? "page" : undefined}>Entrar</Link>
                <Link href="/cadastro" aria-current={caminho === "/cadastro" ? "page" : undefined}>Cadastrar</Link>
              </>
            )
          )}
        </nav>
      </header>
      <main id="conteudo" tabIndex={-1}>
        {falha ? (
          // Não renderiza a tela: ela redirecionaria ao login como se a sessão tivesse acabado.
          <>
            <p className="erro" role="alert">{falha}</p>
            <p>Sua sessão foi mantida.</p>
            <button onClick={() => window.location.reload()}>Tentar novamente</button>
          </>
        ) : (
          children
        )}
      </main>
    </SessaoContext.Provider>
  );
}

/** Leva o visitante ao login. Apenas esconde telas; a autorização de fato é feita pela API. */
export function RequerLogin({ children }: { children: React.ReactNode }) {
  const { usuario, carregando } = useSessao();
  const router = useRouter();

  useEffect(() => {
    if (!carregando && !usuario) router.replace("/login");
  }, [carregando, usuario, router]);

  if (carregando || !usuario) return <Carregando />;
  return <>{children}</>;
}

/** Esconde a tela dos demais perfis; a API é quem autoriza. */
export function RequerPerfil({ perfis, children }: { perfis: Perfil[]; children: React.ReactNode }) {
  return (
    <RequerLogin>
      <ComPerfil perfis={perfis}>{children}</ComPerfil>
    </RequerLogin>
  );
}

function ComPerfil({ perfis, children }: { perfis: Perfil[]; children: React.ReactNode }) {
  const perfil = useSessao().usuario?.perfil;
  if (!perfil || !perfis.includes(perfil)) return <p className="erro">Seu perfil não tem acesso a esta tela.</p>;
  return <>{children}</>;
}

export function SomenteAdmin({ children }: { children: React.ReactNode }) {
  return (
    <RequerLogin>
      <Admin>{children}</Admin>
    </RequerLogin>
  );
}

function Admin({ children }: { children: React.ReactNode }) {
  if (useSessao().usuario?.perfil !== "ADMIN") return <p className="erro">Acesso restrito ao administrador.</p>;
  return <>{children}</>;
}
