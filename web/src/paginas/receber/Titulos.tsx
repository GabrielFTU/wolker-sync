import { Fragment, useEffect, useId, useRef, useState } from 'react'
import { api, mensagemDeErro, type PaginaTitulos, type TituloReceber } from '../../api'
import { formatarData, formatarInteiro, formatarMes, formatarMoeda } from '../../formatos'
import {
  ErroComAcao,
  formatarDocumento,
  parametrosGerais,
  rotuloTipo,
  SituacaoTitulo,
  useDebounce,
  type Estado,
  type FiltrosGerais,
} from './comum'

export type Situacao = 'aberto' | 'vencido' | 'a_vencer' | 'baixado' | 'todos'
export type Ordem = 'vencimento' | 'descricao' | 'cliente' | 'valor'

export type FiltroTitulos = {
  situacao: Situacao
  busca: string
  vencDe: string
  vencAte: string
  emiDe: string
  emiAte: string
  ordem: Ordem
  agrupar: boolean
}

export const filtroTitulosInicial: FiltroTitulos = {
  situacao: 'aberto',
  busca: '',
  vencDe: '',
  vencAte: '',
  emiDe: '',
  emiAte: '',
  ordem: 'vencimento',
  agrupar: true,
}

const TAMANHO_PAGINA = 50

const situacoes: { valor: Situacao; rotulo: string }[] = [
  { valor: 'aberto', rotulo: 'Em aberto' },
  { valor: 'vencido', rotulo: 'Vencidos' },
  { valor: 'a_vencer', rotulo: 'A vencer' },
  { valor: 'baixado', rotulo: 'Recebidos' },
  { valor: 'todos', rotulo: 'Todos' },
]

const ordens: { valor: Ordem; rotulo: string }[] = [
  { valor: 'vencimento', rotulo: 'Vencimento' },
  { valor: 'descricao', rotulo: 'Descrição' },
  { valor: 'cliente', rotulo: 'Cliente' },
  { valor: 'valor', rotulo: 'Maior saldo' },
]

type Props = {
  gerais: FiltrosGerais
  filtro: FiltroTitulos
  aoMudarFiltro: (f: FiltroTitulos) => void
  mostrarEmpresa: boolean
  tentativa: number
  aoTentarDeNovo: () => void
  aoAbrirTitulo: (id: number) => void
}

export function Titulos({ gerais, filtro, aoMudarFiltro, mostrarEmpresa, tentativa, aoTentarDeNovo, aoAbrirTitulo }: Props) {
  const [estado, setEstado] = useState<Estado<PaginaTitulos>>({ estado: 'carregando' })
  const [paginaEscolhida, setPaginaEscolhida] = useState({ chave: '', pagina: 1 })
  const busca = useDebounce(filtro.busca.trim(), 400)
  const topo = useRef<HTMLHeadingElement>(null)
  const { situacao, vencDe, vencAte, emiDe, emiAte, ordem, agrupar } = filtro
  const { empresa, forma, tipo } = gerais
  const chave = [empresa, forma, tipo, situacao, busca, vencDe, vencAte, emiDe, emiAte, ordem, agrupar].join('|')
  const pagina = paginaEscolhida.chave === chave ? paginaEscolhida.pagina : 1

  useEffect(() => {
    const c = new AbortController()
    setEstado((t) => ({ estado: 'carregando', dados: t.dados }))
    const q = parametrosGerais(
      { empresa, forma, tipo },
      { situacao, ordem, agrupar: String(agrupar), pagina: String(pagina), tamanho: String(TAMANHO_PAGINA) },
    )
    if (busca) q.set('busca', busca)
    if (vencDe) q.set('de', vencDe)
    if (vencAte) q.set('ate', vencAte)
    if (emiDe) q.set('emissaoDe', emiDe)
    if (emiAte) q.set('emissaoAte', emiAte)
    api<PaginaTitulos>(`/receber/titulos?${q}`, { sinal: c.signal })
      .then((dados) => setEstado({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setEstado((t) => ({ estado: 'erro', mensagem: mensagemDeErro(e), dados: t.dados }))
      })
    return () => c.abort()
  }, [empresa, forma, tipo, situacao, busca, vencDe, vencAte, emiDe, emiAte, ordem, agrupar, pagina, tentativa])

  function mudarPagina(p: number) {
    setPaginaEscolhida({ chave, pagina: p })
    topo.current?.scrollIntoView({ block: 'start' })
    topo.current?.focus({ preventScroll: true })
  }

  return (
    <section className="cartao" aria-labelledby="titulo-lista">
      <h2 id="titulo-lista" ref={topo} tabIndex={-1}>
        Títulos
      </h2>
      <Filtros filtro={filtro} aoMudar={aoMudarFiltro} />
      <Lista
        estado={estado}
        agrupar={agrupar}
        mostrarEmpresa={mostrarEmpresa}
        mostrarForma={!forma}
        mostrarTipo={!tipo}
        cheque={/cheque/i.test(forma)}
        aoTentarDeNovo={aoTentarDeNovo}
        aoMudarPagina={mudarPagina}
        aoAbrirTitulo={aoAbrirTitulo}
      />
    </section>
  )
}

function Filtros({ filtro: f, aoMudar }: { filtro: FiltroTitulos; aoMudar: (f: FiltroTitulos) => void }) {
  const id = useId()
  const set = <K extends keyof FiltroTitulos>(k: K, v: FiltroTitulos[K]) => aoMudar({ ...f, [k]: v })
  const alterado =
    f.busca || f.vencDe || f.vencAte || f.emiDe || f.emiAte || f.situacao !== filtroTitulosInicial.situacao
  return (
    <div className="filtros-titulos">
      <div className="filtros">
        <div className="campo">
          <label htmlFor={`${id}-sit`}>Situação</label>
          <select id={`${id}-sit`} value={f.situacao} onChange={(e) => set('situacao', e.target.value as Situacao)}>
            {situacoes.map((s) => (
              <option key={s.valor} value={s.valor}>
                {s.rotulo}
              </option>
            ))}
          </select>
        </div>
        <div className="campo campo-crescer">
          <label htmlFor={`${id}-busca`}>Cliente, descrição, documento ou nº do cheque</label>
          <input
            id={`${id}-busca`}
            type="search"
            maxLength={100}
            autoComplete="off"
            placeholder="Buscar…"
            value={f.busca}
            onChange={(e) => set('busca', e.target.value)}
          />
        </div>
        <div className="campo">
          <label htmlFor={`${id}-ordem`}>Ordenar por</label>
          <select id={`${id}-ordem`} value={f.ordem} onChange={(e) => set('ordem', e.target.value as Ordem)}>
            {ordens.map((o) => (
              <option key={o.valor} value={o.valor}>
                {o.rotulo}
              </option>
            ))}
          </select>
        </div>
        <label className="caixa-marcar">
          <input type="checkbox" checked={f.agrupar} onChange={(e) => set('agrupar', e.target.checked)} />
          Agrupar por mês
        </label>
      </div>
      <div className="filtros">
        <fieldset className="periodo">
          <legend>Vencimento</legend>
          <div className="campo">
            <label htmlFor={`${id}-vde`}>De</label>
            <input id={`${id}-vde`} type="date" value={f.vencDe} max={f.vencAte || undefined} onChange={(e) => set('vencDe', e.target.value)} />
          </div>
          <div className="campo">
            <label htmlFor={`${id}-vate`}>Até</label>
            <input id={`${id}-vate`} type="date" value={f.vencAte} min={f.vencDe || undefined} onChange={(e) => set('vencAte', e.target.value)} />
          </div>
        </fieldset>
        <fieldset className="periodo">
          <legend>Emissão</legend>
          <div className="campo">
            <label htmlFor={`${id}-ede`}>De</label>
            <input id={`${id}-ede`} type="date" value={f.emiDe} max={f.emiAte || undefined} onChange={(e) => set('emiDe', e.target.value)} />
          </div>
          <div className="campo">
            <label htmlFor={`${id}-eate`}>Até</label>
            <input id={`${id}-eate`} type="date" value={f.emiAte} min={f.emiDe || undefined} onChange={(e) => set('emiAte', e.target.value)} />
          </div>
        </fieldset>
        {alterado && (
          <button
            type="button"
            className="botao botao-fantasma filtros-limpar"
            onClick={() => aoMudar({ ...filtroTitulosInicial, ordem: f.ordem, agrupar: f.agrupar })}
          >
            Limpar filtros
          </button>
        )}
      </div>
    </div>
  )
}

type PropsLista = {
  estado: Estado<PaginaTitulos>
  agrupar: boolean
  mostrarEmpresa: boolean
  mostrarForma: boolean
  mostrarTipo: boolean
  cheque: boolean
  aoTentarDeNovo: () => void
  aoMudarPagina: (p: number) => void
  aoAbrirTitulo: (id: number) => void
}

function Lista(p: PropsLista) {
  const { estado } = p
  const d = estado.dados
  if (!d) {
    if (estado.estado === 'erro')
      return <ErroComAcao texto="Não foi possível carregar os títulos" mensagem={estado.mensagem} aoTentarDeNovo={p.aoTentarDeNovo} />
    return (
      <p role="status" aria-busy="true" className="discreto">
        Carregando títulos…
      </p>
    )
  }

  const colunas = 7 + (p.mostrarForma ? 1 : 0) + (p.mostrarTipo ? 1 : 0)
  const porMes = new Map(d.meses.map((m) => [m.mes ?? '', m]))
  const paginas = Math.max(1, Math.ceil(d.total / d.tamanho))
  const carregando = estado.estado === 'carregando'

  return (
    <div className={carregando ? 'atualizando' : undefined} aria-busy={carregando}>
      {estado.estado === 'erro' && (
        <ErroComAcao texto="Não foi possível atualizar a lista" mensagem={estado.mensagem} aoTentarDeNovo={p.aoTentarDeNovo} />
      )}
      <p className="resumo-lista" role="status">
        {d.total === 0
          ? 'Nenhum título encontrado com esses filtros.'
          : `${formatarInteiro(d.total)} títulos · valor ${formatarMoeda(d.somaValor)} · saldo ${formatarMoeda(d.somaSaldo)}`}
      </p>
      {d.total > 0 && (
        <div className="tabela-rolagem">
          <table className="tabela tabela-titulos">
            <thead>
              <tr>
                <th scope="col">Vencimento / emissão</th>
                <th scope="col">{p.mostrarEmpresa ? 'Cliente / empresa' : 'Cliente'}</th>
                <th scope="col">Descrição</th>
                <th scope="col">{p.cheque ? 'Nº do cheque' : 'Documento'}</th>
                {p.mostrarTipo && <th scope="col">Tipo</th>}
                {p.mostrarForma && <th scope="col">Forma</th>}
                <th scope="col" className="numero">
                  Valor
                </th>
                <th scope="col" className="numero">
                  Saldo
                </th>
                <th scope="col">Situação</th>
              </tr>
            </thead>
            <tbody>
              {d.itens.map((t, i) => {
                const mes = t.mesVencimento ?? ''
                const novoGrupo = p.agrupar && (i === 0 || (d.itens[i - 1].mesVencimento ?? '') !== mes)
                const soma = porMes.get(mes)
                return (
                  <Fragment key={t.id}>
                    {novoGrupo && (
                      <tr className="linha-grupo">
                        <th scope="colgroup" colSpan={colunas}>
                          <span>
                            {formatarMes(mes || null, true)}
                            {i === 0 && d.pagina > 1 && d.itens.length > 0 && <span className="discreto"> (continuação)</span>}
                          </span>
                          {soma && (
                            <span className="linha-grupo-total">
                              {formatarInteiro(soma.quantidade)} {soma.quantidade === 1 ? 'título' : 'títulos'} · valor{' '}
                              {formatarMoeda(soma.valor)} · saldo <strong>{formatarMoeda(soma.saldo)}</strong>
                            </span>
                          )}
                        </th>
                      </tr>
                    )}
                    <Linha titulo={t} {...p} />
                  </Fragment>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
      {paginas > 1 && (
        <nav className="paginacao" aria-label="Páginas de títulos">
          <button
            type="button"
            className="botao botao-secundario botao-pequeno"
            disabled={d.pagina <= 1 || carregando}
            onClick={() => p.aoMudarPagina(d.pagina - 1)}
          >
            Anterior
          </button>
          <span>
            Página {formatarInteiro(d.pagina)} de {formatarInteiro(paginas)}
          </span>
          <button
            type="button"
            className="botao botao-secundario botao-pequeno"
            disabled={d.pagina >= paginas || carregando}
            onClick={() => p.aoMudarPagina(d.pagina + 1)}
          >
            Próxima
          </button>
        </nav>
      )}
    </div>
  )
}

function Linha({ titulo: t, ...p }: PropsLista & { titulo: TituloReceber }) {
  const documento = formatarDocumento(t.documento, t.formaPagamento)
  return (
    <tr>
      <td className="sem-quebra">
        {formatarData(t.vencimento)}
        <span className="sub-linha">emitido {formatarData(t.emissao)}</span>
      </td>
      <td className="celula-texto">
        <button
          type="button"
          className="botao-link"
          onClick={() => p.aoAbrirTitulo(t.id)}
          aria-label={`Ver detalhes do título ${documento} de ${t.cliente ?? 'cliente não informado'}`}
        >
          {t.cliente ?? '(sem cliente)'}
        </button>
        {p.mostrarEmpresa && <span className="sub-linha">{t.empresaNome}</span>}
      </td>
      <td className="celula-texto celula-descricao">{t.descricao || <span className="discreto">—</span>}</td>
      <td className="sem-quebra">
        {documento}
        {t.parcela && <span className="discreto"> · {t.parcela}</span>}
      </td>
      {p.mostrarTipo && <td>{rotuloTipo(t.tipo)}</td>}
      {p.mostrarForma && <td className="sem-quebra">{t.formaPagamento ?? '—'}</td>}
      <td className="numero">{formatarMoeda(t.valor)}</td>
      <td className="numero">{formatarMoeda(t.saldo)}</td>
      <td className="celula-situacao">
        <SituacaoTitulo status={t.status} diasAtraso={t.diasAtraso} />
      </td>
    </tr>
  )
}
