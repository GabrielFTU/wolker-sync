import type { Usuario } from '../api'
import { link } from '../rotas'

export function Inicio({ usuario }: { usuario: Usuario }) {
  return (
    <section className="pagina">
      <h1>Relatórios</h1>
      <div className="cartao vazio">
        <p>
          <strong>Os relatórios ainda estão sendo construídos.</strong>
        </p>
        <p>Fluxo de caixa, contas a pagar e a receber, aging e despesas por competência vão aparecer aqui.</p>
        {usuario.perfil === 'admin' && (
          <p>
            Enquanto isso, cadastre os tokens da Nexus em <a href={link('empresas')}>Empresas</a> para a sincronização
            começar.
          </p>
        )}
      </div>
    </section>
  )
}
