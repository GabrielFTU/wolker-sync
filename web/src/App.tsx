import { useCallback, useEffect, useState } from 'react'
import { api, EVENTO_SESSAO_EXPIRADA, type Usuario } from './api'
import { Layout } from './componentes/Layout'
import { Login } from './paginas/Login'
import { Inicio } from './paginas/Inicio'
import { Empresas } from './paginas/Empresas'
import { MinhaSenha } from './paginas/MinhaSenha'
import { Receber } from './paginas/Receber'
import { useRota } from './rotas'

type Sessao = { estado: 'verificando' } | { estado: 'anonimo'; aviso?: string } | { estado: 'logado'; usuario: Usuario }

export function App() {
  const [sessao, setSessao] = useState<Sessao>({ estado: 'verificando' })
  const rota = useRota()

  useEffect(() => {
    const controle = new AbortController()
    api<{ usuario: Usuario | null }>('/auth/sessao', { sinal: controle.signal })
      .then(({ usuario }) => setSessao(usuario ? { estado: 'logado', usuario } : { estado: 'anonimo' }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setSessao({ estado: 'anonimo' })
      })
    return () => controle.abort()
  }, [])

  useEffect(() => {
    const expirou = () =>
      setSessao((s) => (s.estado === 'logado' ? { estado: 'anonimo', aviso: 'Sua sessão expirou. Entre novamente.' } : s))
    window.addEventListener(EVENTO_SESSAO_EXPIRADA, expirou)
    return () => window.removeEventListener(EVENTO_SESSAO_EXPIRADA, expirou)
  }, [])

  const sair = useCallback(async () => {
    try {
      await api('/auth/logout', { metodo: 'POST' })
    } finally {
      setSessao({ estado: 'anonimo' })
    }
  }, [])

  if (sessao.estado === 'verificando') {
    return (
      <div className="tela-cheia" role="status" aria-busy="true">
        Carregando…
      </div>
    )
  }

  if (sessao.estado === 'anonimo') {
    return <Login aviso={sessao.aviso} aoEntrar={(usuario) => setSessao({ estado: 'logado', usuario })} />
  }

  const { usuario } = sessao
  return (
    <Layout usuario={usuario} rota={rota} aoSair={sair}>
      {rota === 'empresas' ? (
        usuario.perfil === 'admin' ? (
          <Empresas />
        ) : (
          <SemPermissao />
        )
      ) : rota === 'receber' ? (
        <Receber />
      ) : rota === 'senha' ? (
        <MinhaSenha />
      ) : (
        <Inicio usuario={usuario} />
      )}
    </Layout>
  )
}

function SemPermissao() {
  return (
    <section className="pagina">
      <h1>Empresas</h1>
      <p className="aviso" role="alert">
        Só administradores podem ver e alterar as empresas e tokens.
      </p>
    </section>
  )
}
