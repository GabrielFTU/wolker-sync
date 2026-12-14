import type { ReactNode } from 'react'
import type { Usuario } from '../api'
import { link, type Rota } from '../rotas'

type Props = { usuario: Usuario; rota: Rota; aoSair: () => void; children: ReactNode }

const nomesPerfil: Record<Usuario['perfil'], string> = {
  admin: 'Administrador',
  financeiro: 'Financeiro',
  leitura: 'Leitura',
}

export function Layout({ usuario, rota, aoSair, children }: Props) {
  const atual = (r: Rota) => (rota === r ? 'page' : undefined)
  return (
    <div className="app">
      <a className="pular" href="#conteudo">
        Pular para o conteúdo
      </a>
      <header className="topo">
        <a className="marca" href={link('inicio')}>
          <img src="/favicon.svg" alt="" width={28} height={28} />
          <span>Elite Financeiro</span>
        </a>
        <nav aria-label="Principal" className="menu">
          <a href={link('inicio')} aria-current={atual('inicio')}>
            Relatórios
          </a>
          <a href={link('receber')} aria-current={atual('receber')}>
            Contas a receber
          </a>
          {usuario.perfil === 'admin' && (
            <a href={link('empresas')} aria-current={atual('empresas')}>
              Empresas
            </a>
          )}
          <a href={link('senha')} aria-current={atual('senha')}>
            Minha senha
          </a>
        </nav>
        <div className="usuario">
          <span className="usuario-nome" title={usuario.email}>
            {usuario.nome}
            <small>{nomesPerfil[usuario.perfil]}</small>
          </span>
          <button type="button" className="botao botao-secundario" onClick={aoSair}>
            Sair
          </button>
        </div>
      </header>
      <main id="conteudo" tabIndex={-1}>
        {children}
      </main>
    </div>
  )
}
