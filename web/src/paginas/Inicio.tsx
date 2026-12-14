import type { Usuario } from '../api'
import { link } from '../rotas'

export function Inicio({ usuario }: { usuario: Usuario }) {
  return (
    <section className="pagina">
      <h1>Relatórios</h1>
      <ul className="lista-relatorios">
        <li>
          <a className="cartao cartao-link" href={link('receber')}>
            <strong>Contas a receber</strong>
            <span className="discreto">Em aberto, vencido, atraso por faixa, maiores devedores e lista de títulos.</span>
          </a>
        </li>
        <li className="cartao vazio">
          <strong>Em breve</strong>
          <span>Contas a pagar, fluxo de caixa e despesas por competência.</span>
        </li>
      </ul>
      {usuario.perfil === 'admin' && (
        <p className="discreto">
          Os dados vêm da sincronização com a Nexus. Confira o andamento em <a href={link('empresas')}>Empresas</a>.
        </p>
      )}
    </section>
  )
}
