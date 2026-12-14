import { useEffect, useState } from 'react'
import type { GrupoSaldo } from '../../api'
import { formatarInteiro, formatarMoeda } from '../../formatos'

export type Estado<T> =
  | { estado: 'carregando'; dados?: T }
  | { estado: 'erro'; mensagem: string; dados?: T }
  | { estado: 'pronto'; dados: T }

export type FiltrosGerais = { empresa: string; forma: string; tipo: string }

export function parametrosGerais(f: FiltrosGerais, extra?: Record<string, string>): URLSearchParams {
  const q = new URLSearchParams(extra)
  if (f.empresa) q.set('empresa', f.empresa)
  if (f.forma) q.set('forma', f.forma)
  if (f.tipo) q.set('tipo', f.tipo)
  return q
}

export function useDebounce<T>(valor: T, ms: number): T {
  const [atrasado, setAtrasado] = useState(valor)
  useEffect(() => {
    const t = window.setTimeout(() => setAtrasado(valor), ms)
    return () => window.clearTimeout(t)
  }, [valor, ms])
  return atrasado
}

const nomesTipo: Record<string, string> = {
  MANUAL: 'Manual',
  DOCUMENTO_FISCAL: 'Documento fiscal',
  NOTA_CREDITO: 'Nota de crédito',
  RENEGOCIACAO: 'Renegociação',
  ANTECIPACAO: 'Antecipação',
  ADIANTAMENTO: 'Adiantamento',
  CREDENCIADORA: 'Credenciadora',
  OUTRO: 'Outro',
}

export function rotuloTipo(tipo: string | null | undefined): string {
  if (!tipo) return '—'
  return nomesTipo[tipo] ?? tipo
}

const nomesStatus: Record<string, string> = {
  ABERTA: 'Em aberto',
  PARCIAL: 'Parcialmente recebido',
  BAIXADA: 'Recebido',
  CANCELADA: 'Cancelado',
  RENEGOCIADA: 'Renegociado',
  REALIZADO: 'Realizado',
}

export function rotuloStatus(status: string | null | undefined): string {
  if (!status) return '—'
  return nomesStatus[status] ?? status
}

export function ehCheque(forma: string | null | undefined): boolean {
  return /cheque/i.test(forma ?? '')
}

export function formatarDocumento(documento: string | null | undefined, forma: string | null | undefined): string {
  if (!documento) return '—'
  if (ehCheque(forma) && /^\d{1,6}$/.test(documento)) return documento.padStart(6, '0')
  return documento
}

type PropsSituacao = { status: string | null; diasAtraso: number | null }

export function SituacaoTitulo({ status, diasAtraso }: PropsSituacao) {
  const aberto = status === 'ABERTA' || status === 'PARCIAL'
  const parcial = status === 'PARCIAL' ? ' (parcial)' : ''
  if (!aberto) return <span className="discreto">{rotuloStatus(status)}</span>
  const dias = diasAtraso
  if (dias == null) return <span>Em aberto{parcial}</span>
  if (dias > 0)
    return (
      <span className="texto-erro">
        Vencido há {formatarInteiro(dias)} {dias === 1 ? 'dia' : 'dias'}
        {parcial}
      </span>
    )
  if (dias === 0) return <span className="texto-andamento">Vence hoje{parcial}</span>
  return (
    <span>
      Vence em {formatarInteiro(-dias)} {dias === -1 ? 'dia' : 'dias'}
      {parcial}
    </span>
  )
}

type PropsErro = { texto: string; mensagem: string; aoTentarDeNovo: () => void }

export function ErroComAcao({ texto, mensagem, aoTentarDeNovo }: PropsErro) {
  return (
    <div className="erro erro-com-acao" role="alert">
      <span>
        {texto}: {mensagem}
      </span>
      <button type="button" className="botao botao-secundario botao-pequeno" onClick={aoTentarDeNovo}>
        Tentar de novo
      </button>
    </div>
  )
}

type PropsGrupos = {
  titulo: string
  legenda: string
  grupos: GrupoSaldo[]
  rotuloColuna: string
  rotuloSaldo: string
  rotuloVencido: string
  rotuloQuantidade: string
  formatarRotulo?: (g: GrupoSaldo) => string
  aoEscolher?: (g: GrupoSaldo) => void
  descreverAcao?: (rotulo: string) => string
  vazio: string
  vencidoAlerta?: boolean
}

export function TabelaGrupos(p: PropsGrupos) {
  const rotulo = (g: GrupoSaldo) => (p.formatarRotulo ? p.formatarRotulo(g) : g.rotulo)
  const maior = Math.max(...p.grupos.map((g) => Math.abs(g.saldo)), 0)
  const total = p.grupos.reduce((s, g) => s + g.saldo, 0)
  return (
    <section className="cartao" aria-label={p.titulo}>
      <h2>{p.titulo}</h2>
      {p.grupos.length === 0 ? (
        <p className="discreto">{p.vazio}</p>
      ) : (
        <div className="tabela-rolagem">
          <table className="tabela tabela-grupos">
            <caption className="sr-only">{p.legenda}</caption>
            <thead>
              <tr>
                <th scope="col">{p.rotuloColuna}</th>
                <th scope="col" className="numero">
                  {p.rotuloSaldo}
                </th>
                <th scope="col" className="numero">
                  {p.rotuloVencido}
                </th>
                <th scope="col" className="numero">
                  {p.rotuloQuantidade}
                </th>
              </tr>
            </thead>
            <tbody>
              {p.grupos.map((g) => {
                const nome = rotulo(g)
                const largura = maior > 0 ? Math.max((Math.abs(g.saldo) / maior) * 100, g.saldo !== 0 ? 1 : 0) : 0
                return (
                  <tr key={g.chave || '__vazio'}>
                    <th scope="row" className="celula-texto">
                      {p.aoEscolher ? (
                        <button
                          type="button"
                          className="botao-link"
                          onClick={() => p.aoEscolher?.(g)}
                          aria-label={p.descreverAcao ? p.descreverAcao(nome) : undefined}
                        >
                          {nome}
                        </button>
                      ) : (
                        nome
                      )}
                      <span className="barra-trilho barra-trilho-fina" aria-hidden="true">
                        <span className="barra" style={{ width: `${largura}%` }} />
                      </span>
                    </th>
                    <td className="numero">{formatarMoeda(g.saldo)}</td>
                    <td className={`numero${p.vencidoAlerta && g.vencido !== 0 ? ' texto-erro' : ''}`}>
                      {g.vencido !== 0 ? formatarMoeda(g.vencido) : '—'}
                    </td>
                    <td className="numero discreto">{formatarInteiro(g.quantidade)}</td>
                  </tr>
                )
              })}
            </tbody>
            {p.grupos.length > 1 && (
              <tfoot>
                <tr>
                  <th scope="row">Total</th>
                  <td className="numero">{formatarMoeda(total)}</td>
                  <td className="numero">{formatarMoeda(p.grupos.reduce((s, g) => s + g.vencido, 0))}</td>
                  <td className="numero">{formatarInteiro(p.grupos.reduce((s, g) => s + g.quantidade, 0))}</td>
                </tr>
              </tfoot>
            )}
          </table>
        </div>
      )}
    </section>
  )
}
