import { useEffect, useId, useRef, useState } from 'react'
import {
  api,
  mensagemDeErro,
  type EmpresaOpcao,
  type FaixaAtraso,
  type PaginaTitulos,
  type ResumoReceber,
  type TituloReceber,
} from '../api'
import {
  formatarData,
  formatarDataHora,
  formatarInteiro,
  formatarMoeda,
  formatarPercentual,
} from '../formatos'

type Situacao = 'aberto' | 'vencido' | 'a_vencer' | 'baixado' | 'todos'
type Estado<T> = { estado: 'carregando'; dados?: T } | { estado: 'erro'; mensagem: string; dados?: T } | { estado: 'pronto'; dados: T }

const TAMANHO_PAGINA = 50

const situacoes: { valor: Situacao; rotulo: string }[] = [
  { valor: 'aberto', rotulo: 'Em aberto' },
  { valor: 'vencido', rotulo: 'Vencidos' },
  { valor: 'a_vencer', rotulo: 'A vencer' },
  { valor: 'baixado', rotulo: 'Recebidos' },
  { valor: 'todos', rotulo: 'Todos' },
]

const rotulosFaixa: Record<FaixaAtraso['faixa'], string> = {
  A_VENCER: 'A vencer',
  '1_30': '1 a 30 dias',
  '31_60': '31 a 60 dias',
  '61_90': '61 a 90 dias',
  MAIS_90: 'Mais de 90 dias',
}

function useDebounce<T>(valor: T, ms: number): T {
  const [atrasado, setAtrasado] = useState(valor)
  useEffect(() => {
    const t = window.setTimeout(() => setAtrasado(valor), ms)
    return () => window.clearTimeout(t)
  }, [valor, ms])
  return atrasado
}

export function Receber() {
  const [empresas, setEmpresas] = useState<EmpresaOpcao[]>([])
  const [empresa, setEmpresa] = useState('')
  const [formas, setFormas] = useState<string[]>([])
  const [forma, setForma] = useState('')
  const [situacao, setSituacao] = useState<Situacao>('aberto')
  const [busca, setBusca] = useState('')
  const [de, setDe] = useState('')
  const [ate, setAte] = useState('')
  const [paginaEscolhida, setPaginaEscolhida] = useState({ chave: '', pagina: 1 })
  const [resumo, setResumo] = useState<Estado<ResumoReceber>>({ estado: 'carregando' })
  const [titulos, setTitulos] = useState<Estado<PaginaTitulos>>({ estado: 'carregando' })
  const [tentativa, setTentativa] = useState(0)
  const buscaAplicada = useDebounce(busca.trim(), 400)
  const tituloLista = useRef<HTMLHeadingElement>(null)
  const idEmpresa = useId()
  const idForma = useId()
  const chaveFiltros = [empresa, forma, situacao, buscaAplicada, de, ate].join('|')
  const pagina = paginaEscolhida.chave === chaveFiltros ? paginaEscolhida.pagina : 1
  const setPagina = (p: number) => setPaginaEscolhida({ chave: chaveFiltros, pagina: p })

  useEffect(() => {
    const c = new AbortController()
    api<EmpresaOpcao[]>('/filtros/empresas', { sinal: c.signal })
      .then(setEmpresas)
      .catch(() => setEmpresas([]))
    api<string[]>('/filtros/formas-pagamento-receber', { sinal: c.signal })
      .then(setFormas)
      .catch(() => setFormas([]))
    return () => c.abort()
  }, [])

  useEffect(() => {
    const c = new AbortController()
    setResumo((r) => ({ estado: 'carregando', dados: r.dados }))
    const q = new URLSearchParams()
    if (empresa) q.set('empresa', empresa)
    if (forma) q.set('forma', forma)
    api<ResumoReceber>(`/receber/resumo?${q}`, { sinal: c.signal })
      .then((dados) => setResumo({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setResumo((r) => ({ estado: 'erro', mensagem: mensagemDeErro(e), dados: r.dados }))
      })
    return () => c.abort()
  }, [empresa, forma, tentativa])

  useEffect(() => {
    const c = new AbortController()
    setTitulos((t) => ({ estado: 'carregando', dados: t.dados }))
    const q = new URLSearchParams({ situacao, pagina: String(pagina), tamanho: String(TAMANHO_PAGINA) })
    if (empresa) q.set('empresa', empresa)
    if (forma) q.set('forma', forma)
    if (buscaAplicada) q.set('busca', buscaAplicada)
    if (de) q.set('de', de)
    if (ate) q.set('ate', ate)
    api<PaginaTitulos>(`/receber/titulos?${q}`, { sinal: c.signal })
      .then((dados) => setTitulos({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setTitulos((t) => ({ estado: 'erro', mensagem: mensagemDeErro(e), dados: t.dados }))
      })
    return () => c.abort()
  }, [empresa, forma, situacao, buscaAplicada, de, ate, pagina, tentativa])

  function verCliente(nome: string) {
    setBusca(nome)
    setSituacao('aberto')
    tituloLista.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
    tituloLista.current?.focus({ preventScroll: true })
  }

  const r = resumo.dados
  return (
    <section className="pagina">
      <div className="pagina-cabecalho">
        <div>
          <h1>Contas a receber</h1>
          <p className="subtitulo">
            {r ? (
              <>
                Posição de {formatarData(r.totais.hoje)} · dados sincronizados em{' '}
                {r.ultimaSincronizacao ? formatarDataHora(r.ultimaSincronizacao) : '—'}
              </>
            ) : (
              'Carregando…'
            )}
          </p>
        </div>
        <div className="filtros-topo">
        {formas.length > 0 && (
          <div className="campo campo-inline">
            <label htmlFor={idForma}>Forma de pagamento</label>
            <select id={idForma} value={forma} onChange={(e) => setForma(e.target.value)}>
              <option value="">Todas as formas</option>
              {formas.map((f) => (
                <option key={f} value={f}>
                  {f}
                </option>
              ))}
            </select>
          </div>
        )}
        {empresas.length > 1 && (
          <div className="campo campo-inline">
            <label htmlFor={idEmpresa}>Empresa</label>
            <select id={idEmpresa} value={empresa} onChange={(e) => setEmpresa(e.target.value)}>
              <option value="">Todas as empresas</option>
              {empresas.map((e) => (
                <option key={e.id} value={e.id}>
                  {e.nome}
                </option>
              ))}
            </select>
          </div>
        )}
        </div>
      </div>

      {forma && (
        <p className="aviso">
          Mostrando só títulos com forma de pagamento <strong>{forma}</strong>.{' '}
          <button type="button" className="botao-link" onClick={() => setForma('')}>
            Ver todas as formas
          </button>
        </p>
      )}

      {resumo.estado === 'erro' && (
        <div className="erro erro-com-acao" role="alert">
          <span>Não foi possível carregar o resumo: {resumo.mensagem}</span>
          <button type="button" className="botao botao-secundario botao-pequeno" onClick={() => setTentativa((t) => t + 1)}>
            Tentar de novo
          </button>
        </div>
      )}

      {!r && resumo.estado === 'carregando' && (
        <p className="cartao" role="status" aria-busy="true">
          Carregando resumo…
        </p>
      )}

      {r && (
        <div className={resumo.estado === 'carregando' ? 'atualizando' : undefined} aria-busy={resumo.estado === 'carregando'}>
          <Indicadores resumo={r} />
          <div className="grade-2">
            <Faixas faixas={r.faixas} />
            <Devedores devedores={r.maioresDevedores} aoVerCliente={verCliente} />
          </div>
        </div>
      )}

      <section className="cartao" aria-labelledby="titulo-lista">
        <h2 id="titulo-lista" ref={tituloLista} tabIndex={-1}>
          Títulos
        </h2>
        <FiltrosTitulos
          situacao={situacao}
          busca={busca}
          de={de}
          ate={ate}
          aoMudarSituacao={setSituacao}
          aoMudarBusca={setBusca}
          aoMudarDe={setDe}
          aoMudarAte={setAte}
        />
        <ListaTitulos
          estado={titulos}
          mostrarEmpresa={!empresa && empresas.length > 1}
          mostrarForma={!forma}
          ehCheque={/cheque/i.test(forma)}
          aoTentarDeNovo={() => setTentativa((t) => t + 1)}
          aoMudarPagina={(p) => {
            setPagina(p)
            tituloLista.current?.scrollIntoView({ block: 'start' })
          }}
        />
      </section>
    </section>
  )
}

function Indicadores({ resumo }: { resumo: ResumoReceber }) {
  const t = resumo.totais
  const pctVencido = t.totalAberto > 0 ? t.vencido / t.totalAberto : 0
  return (
    <ul className="indicadores" aria-label="Indicadores">
      <li className="indicador">
        <span className="indicador-rotulo">Em aberto</span>
        <span className="indicador-valor">{formatarMoeda(t.totalAberto)}</span>
        <span className="indicador-detalhe">{formatarInteiro(t.qtdAberto)} títulos</span>
      </li>
      <li className="indicador indicador-alerta">
        <span className="indicador-rotulo">Vencido</span>
        <span className="indicador-valor">{formatarMoeda(t.vencido)}</span>
        <span className="indicador-detalhe">
          {formatarInteiro(t.qtdVencido)} títulos · {formatarPercentual(pctVencido)} do aberto
        </span>
      </li>
      <li className="indicador">
        <span className="indicador-rotulo">A vencer</span>
        <span className="indicador-valor">{formatarMoeda(t.aVencer)}</span>
        <span className="indicador-detalhe">{formatarInteiro(t.qtdAVencer)} títulos</span>
      </li>
      <li className="indicador">
        <span className="indicador-rotulo">Vence nos próximos 7 dias</span>
        <span className="indicador-valor">{formatarMoeda(t.proximos7Dias)}</span>
        <span className="indicador-detalhe">{formatarInteiro(t.qtdProximos7Dias)} títulos</span>
      </li>
    </ul>
  )
}

function Faixas({ faixas }: { faixas: FaixaAtraso[] }) {
  const maior = Math.max(...faixas.map((f) => f.saldo), 0)
  return (
    <section className="cartao" aria-labelledby="titulo-faixas">
      <h2 id="titulo-faixas">Saldo em aberto por atraso</h2>
      <table className="tabela-barras">
        <caption className="sr-only">Saldo em aberto por faixa de dias de atraso</caption>
        <thead className="sr-only">
          <tr>
            <th scope="col">Faixa</th>
            <th scope="col">Saldo</th>
            <th scope="col">Títulos</th>
          </tr>
        </thead>
        <tbody>
          {faixas.map((f) => (
            <tr key={f.faixa} title={`${rotulosFaixa[f.faixa]}: ${formatarMoeda(f.saldo)} em ${f.quantidade} títulos`}>
              <th scope="row">{rotulosFaixa[f.faixa]}</th>
              <td className="barra-celula">
                <span className="barra-trilho" aria-hidden="true">
                  <span
                    className={`barra${f.faixa === 'A_VENCER' ? ' barra-suave' : ''}`}
                    style={{ width: maior > 0 ? `${Math.max((f.saldo / maior) * 100, f.saldo > 0 ? 1 : 0)}%` : '0%' }}
                  />
                </span>
                <span className="barra-valor">{formatarMoeda(f.saldo)}</span>
              </td>
              <td className="numero discreto">{formatarInteiro(f.quantidade)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

type PropsDevedores = { devedores: ResumoReceber['maioresDevedores']; aoVerCliente: (nome: string) => void }

function Devedores({ devedores, aoVerCliente }: PropsDevedores) {
  return (
    <section className="cartao" aria-labelledby="titulo-devedores">
      <h2 id="titulo-devedores">Maiores saldos vencidos</h2>
      {devedores.length === 0 ? (
        <p className="discreto">Nenhum título em aberto.</p>
      ) : (
        <div className="tabela-rolagem">
          <table className="tabela">
            <thead>
              <tr>
                <th scope="col">Cliente</th>
                <th scope="col" className="numero">
                  Vencido
                </th>
                <th scope="col" className="numero">
                  Em aberto
                </th>
                <th scope="col" className="numero">
                  Maior atraso
                </th>
              </tr>
            </thead>
            <tbody>
              {devedores.map((d) => (
                <tr key={d.nome}>
                  <td className="celula-texto">
                    <button
                      type="button"
                      className="botao-link"
                      onClick={() => aoVerCliente(d.nome)}
                      aria-label={`Ver títulos em aberto de ${d.nome}`}
                    >
                      {d.nome}
                    </button>
                    <span className="discreto texto-pequeno"> · {formatarInteiro(d.quantidade)} títulos</span>
                  </td>
                  <td className="numero">{d.vencido > 0 ? formatarMoeda(d.vencido) : '—'}</td>
                  <td className="numero">{formatarMoeda(d.aberto)}</td>
                  <td className="numero">{d.maiorAtraso ? `${formatarInteiro(d.maiorAtraso)} dias` : '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

type PropsFiltros = {
  situacao: Situacao
  busca: string
  de: string
  ate: string
  aoMudarSituacao: (s: Situacao) => void
  aoMudarBusca: (s: string) => void
  aoMudarDe: (s: string) => void
  aoMudarAte: (s: string) => void
}

function FiltrosTitulos(p: PropsFiltros) {
  const id = useId()
  return (
    <div className="filtros">
      <div className="campo">
        <label htmlFor={`${id}-sit`}>Situação</label>
        <select id={`${id}-sit`} value={p.situacao} onChange={(e) => p.aoMudarSituacao(e.target.value as Situacao)}>
          {situacoes.map((s) => (
            <option key={s.valor} value={s.valor}>
              {s.rotulo}
            </option>
          ))}
        </select>
      </div>
      <div className="campo campo-crescer">
        <label htmlFor={`${id}-busca`}>Cliente, documento ou nº do cheque</label>
        <input
          id={`${id}-busca`}
          type="search"
          maxLength={100}
          autoComplete="off"
          placeholder="Buscar…"
          value={p.busca}
          onChange={(e) => p.aoMudarBusca(e.target.value)}
        />
      </div>
      <div className="campo">
        <label htmlFor={`${id}-de`}>Vencimento de</label>
        <input id={`${id}-de`} type="date" value={p.de} max={p.ate || undefined} onChange={(e) => p.aoMudarDe(e.target.value)} />
      </div>
      <div className="campo">
        <label htmlFor={`${id}-ate`}>até</label>
        <input id={`${id}-ate`} type="date" value={p.ate} min={p.de || undefined} onChange={(e) => p.aoMudarAte(e.target.value)} />
      </div>
      {(p.busca || p.de || p.ate || p.situacao !== 'aberto') && (
        <button
          type="button"
          className="botao botao-fantasma filtros-limpar"
          onClick={() => {
            p.aoMudarBusca('')
            p.aoMudarDe('')
            p.aoMudarAte('')
            p.aoMudarSituacao('aberto')
          }}
        >
          Limpar filtros
        </button>
      )}
    </div>
  )
}

type PropsLista = {
  estado: Estado<PaginaTitulos>
  mostrarEmpresa: boolean
  mostrarForma: boolean
  ehCheque: boolean
  aoTentarDeNovo: () => void
  aoMudarPagina: (p: number) => void
}

function ListaTitulos({ estado, mostrarEmpresa, mostrarForma, ehCheque, aoTentarDeNovo, aoMudarPagina }: PropsLista) {
  const d = estado.dados
  if (!d) {
    if (estado.estado === 'erro') {
      return (
        <div className="erro erro-com-acao" role="alert">
          <span>Não foi possível carregar os títulos: {estado.mensagem}</span>
          <button type="button" className="botao botao-secundario botao-pequeno" onClick={aoTentarDeNovo}>
            Tentar de novo
          </button>
        </div>
      )
    }
    return (
      <p role="status" aria-busy="true" className="discreto">
        Carregando títulos…
      </p>
    )
  }

  const paginas = Math.max(1, Math.ceil(d.total / d.tamanho))
  return (
    <div className={estado.estado === 'carregando' ? 'atualizando' : undefined} aria-busy={estado.estado === 'carregando'}>
      {estado.estado === 'erro' && (
        <p className="erro" role="alert">
          {estado.mensagem}
        </p>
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
                <th scope="col">Vencimento</th>
                <th scope="col">Cliente</th>
                <th scope="col">{ehCheque ? 'Nº do cheque' : 'Documento'}</th>
                {mostrarForma && <th scope="col">Forma</th>}
                {mostrarEmpresa && <th scope="col">Empresa</th>}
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
              {d.itens.map((t) => (
                <tr key={t.id}>
                  <td className="sem-quebra">{formatarData(t.vencimento)}</td>
                  <td className="celula-texto">{t.cliente ?? '—'}</td>
                  <td className="sem-quebra">
                    {formatarDocumento(t)}
                    {t.parcela && <span className="discreto"> · {t.parcela}</span>}
                  </td>
                  {mostrarForma && <td className="sem-quebra">{t.formaPagamento ?? '—'}</td>}
                  {mostrarEmpresa && <td className="celula-texto">{t.empresaNome}</td>}
                  <td className="numero">{formatarMoeda(t.valor)}</td>
                  <td className="numero">{formatarMoeda(t.saldo)}</td>
                  <td className="sem-quebra">
                    <SituacaoTitulo titulo={t} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {paginas > 1 && (
        <nav className="paginacao" aria-label="Páginas de títulos">
          <button
            type="button"
            className="botao botao-secundario botao-pequeno"
            disabled={d.pagina <= 1 || estado.estado === 'carregando'}
            onClick={() => aoMudarPagina(d.pagina - 1)}
          >
            Anterior
          </button>
          <span>
            Página {formatarInteiro(d.pagina)} de {formatarInteiro(paginas)}
          </span>
          <button
            type="button"
            className="botao botao-secundario botao-pequeno"
            disabled={d.pagina >= paginas || estado.estado === 'carregando'}
            onClick={() => aoMudarPagina(d.pagina + 1)}
          >
            Próxima
          </button>
        </nav>
      )}
    </div>
  )
}

function formatarDocumento(t: TituloReceber): string {
  if (!t.documento) return '—'
  if (/cheque/i.test(t.formaPagamento ?? '') && /^\d{1,6}$/.test(t.documento)) return t.documento.padStart(6, '0')
  return t.documento
}

const nomesStatus: Record<string, string> = {
  BAIXADA: 'Recebido',
  CANCELADA: 'Cancelado',
  RENEGOCIADA: 'Renegociado',
  REALIZADO: 'Realizado',
}

function SituacaoTitulo({ titulo }: { titulo: TituloReceber }) {
  const aberto = titulo.status === 'ABERTA' || titulo.status === 'PARCIAL'
  const parcial = titulo.status === 'PARCIAL' ? ' (parcial)' : ''
  if (!aberto) return <span className="discreto">{nomesStatus[titulo.status ?? ''] ?? titulo.status ?? '—'}</span>
  const dias = titulo.diasAtraso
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
