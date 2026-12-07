"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { api, apagarToken, lerToken, mensagemDe, salvarToken, SESSAO_ENCERRADA, type Usuario } from "@/lib/api";

interface Sessao {
  usuario: Usuario | null;
  carregando: boolean;
  /** A API recusou o token: o login explica por que o usuário foi parar lá. */
  encerrada: boolean;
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
  const [usuario, setUsuario] = useState<Usuario | null>(null);
  const [carregando, setCarregando] = useState(true);

  const [encerrada, setEncerrada] = useState(false);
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
  }, []);

  const sair = useCallback(() => {
    apagarToken();
    setUsuario(null);
    setEncerrada(false);
    router.push("/login");
  }, [router]);

  return (
    <SessaoContext.Provider value={{ usuario, carregando, encerrada, entrar, sair }}>
      <nav>
        <Link href="/">Reservas de Salas</Link>
        {usuario?.perfil === "ADMIN" && (
          <>
            <Link href="/solicitacoes">Solicitações</Link>
            <Link href="/usuarios">Usuários</Link>
          </>
        )}
        <span className="espaco" />
        {usuario ? (
          <>
            <span>
              {usuario.nome} ({usuario.perfil})
            </span>
            <button onClick={sair}>Sair</button>
          </>
        ) : (
          !carregando &&
          !falha && (
            <>
              <Link href="/login">Entrar</Link>
              <Link href="/cadastro">Cadastrar</Link>
            </>
          )
        )}
      </nav>
      <main>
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

/** Apenas esconde telas na interface; a autorização de fato é feita pela API. */
export function SomenteAdmin({ children }: { children: React.ReactNode }) {
  const { usuario, carregando } = useSessao();
  const router = useRouter();

  useEffect(() => {
    if (!carregando && !usuario) router.replace("/login");
  }, [carregando, usuario, router]);

  if (carregando || !usuario) return <p>Carregando…</p>;
  if (usuario.perfil !== "ADMIN") return <p className="erro">Acesso restrito ao administrador.</p>;
  return <>{children}</>;
}
