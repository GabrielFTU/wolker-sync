import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import { api, mensagemDeErro, type EmpresaOpcao, type ResumoReceber } from '../api'
import { formatarData, formatarDataHora } from '../formatos'
import { ErroComAcao, parametrosGerais, rotuloTipo, type Estado, type FiltrosGerais } from './receber/comum'
import { DetalheTitulo } from './receber/DetalheTitulo'
import { isoData, periodoMesAtual, Recebimentos, type Periodo } from './receber/Recebimentos'
import { filtroTitulosInicial, Titulos, type FiltroTitulos } from './receber/Titulos'
import { VisaoGeral } from './receber/VisaoGeral'

type Aba = 'geral' | 'titulos' | 'recebimentos'

const abas: { valor: Aba; rotulo: string }[] = [
  { valor: 'geral', rotulo: 'Visão geral' },
  { valor: 'titulos', rotulo: 'Títulos' },
  { valor: 'recebimentos', rotulo: 'Recebimentos' },
]

export function Receber() {
  const [empresas, setEmpresas] = useState<EmpresaOpcao[]>([])
  const [formas, setFormas] = useState<string[]>([])
  const [tipos, setTipos] = useState<string[]>([])
  const [gerais, setGerais] = useState<FiltrosGerais>({ empresa: '', forma: '', tipo: '' })
  const [aba, setAba] = useState<Aba>('geral')
  const [filtroTitulos, setFiltroTitulos] = useState<FiltroTitulos>(filtroTitulosInicial)
  const [periodo, setPeriodo] = useState<Periodo>(periodoMesAtual)
  const [resumo, setResumo] = useState<Estado<ResumoReceber>>({ estado: 'carregando' })
  const [tentativa, setTentativa] = useState(0)
  const [tituloAberto, setTituloAberto] = useState<number | null>(null)
  const refsAbas = useRef<Partial<Record<Aba, HTMLButtonElement | null>>>({})
  const id = useId()
  const { empresa, forma, tipo } = gerais
  const tentarDeNovo = () => setTentativa((t) => t + 1)
  const mudarGeral = (k: keyof FiltrosGerais, v: string) => setGerais((g) => ({ ...g, [k]: v }))

  useEffect(() => {
    const c = new AbortController()
    api<EmpresaOpcao[]>('/filtros/empresas', { sinal: c.signal }).then(setEmpresas).catch(() => setEmpresas([]))
    api<string[]>('/filtros/formas-pagamento-receber', { sinal: c.signal }).then(setFormas).catch(() => setFormas([]))
    api<string[]>('/filtros/tipos-receber', { sinal: c.signal }).then(setTipos).catch(() => setTipos([]))
    return () => c.abort()
  }, [])

  useEffect(() => {
    const c = new AbortController()
    setResumo((r) => ({ estado: 'carregando', dados: r.dados }))
    api<ResumoReceber>(`/receber/resumo?${parametrosGerais({ empresa, forma, tipo })}`, { sinal: c.signal })
      .then((dados) => setResumo({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setResumo((r) => ({ estado: 'erro', mensagem: mensagemDeErro(e), dados: r.dados }))
      })
    return () => c.abort()
  }, [empresa, forma, tipo, tentativa])

  function irPara(nova: Aba) {
    setAba(nova)
    refsAbas.current[nova]?.focus()
  }

  function teclaAba(e: KeyboardEvent<HTMLDivElement>) {
    const i = abas.findIndex((a) => a.valor === aba)
    const alvo =
      e.key === 'ArrowRight' ? abas[(i + 1) % abas.length]
      : e.key === 'ArrowLeft' ? abas[(i - 1 + abas.length) % abas.length]
      : e.key === 'Home' ? abas[0]
      : e.key === 'End' ? abas[abas.length - 1]
      : null
    if (!alvo) return
    e.preventDefault()
    irPara(alvo.valor)
  }

  function verTitulos(f: Partial<FiltroTitulos>) {
    setFiltroTitulos({ ...filtroTitulosInicial, ordem: filtroTitulos.ordem, agrupar: filtroTitulos.agrupar, ...f })
    irPara('titulos')
  }

  function verMes(mes: string) {
    const [a, m] = mes.split('-').map(Number)
    verTitulos({ vencDe: isoData(a, m, 1), vencAte: isoData(a, m + 1, 0) })
  }

  const r = resumo.dados
  const variasEmpresas = empresas.length > 1
  const avisos = [
    forma && { chave: 'forma' as const, texto: `forma de pagamento ${forma}` },
    tipo && { chave: 'tipo' as const, texto: `tipo ${rotuloTipo(tipo)}` },
  ].filter(Boolean) as { chave: keyof FiltrosGerais; texto: string }[]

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
          {variasEmpresas && (
            <Seletor
              id={`${id}-empresa`}
              rotulo="Empresa"
              todos="Todas as empresas"
              valor={empresa}
              opcoes={empresas.map((e) => ({ valor: String(e.id), rotulo: e.nome }))}
              aoMudar={(v) => mudarGeral('empresa', v)}
            />
          )}
          {formas.length > 0 && (
            <Seletor
              id={`${id}-forma`}
              rotulo="Forma de pagamento"
              todos="Todas as formas"
              valor={forma}
              opcoes={formas.map((f) => ({ valor: f, rotulo: f }))}
              aoMudar={(v) => mudarGeral('forma', v)}
            />
          )}
          {tipos.length > 1 && (
            <Seletor
              id={`${id}-tipo`}
              rotulo="Tipo de título"
              todos="Todos os tipos"
              valor={tipo}
              opcoes={tipos.map((t) => ({ valor: t, rotulo: rotuloTipo(t) }))}
              aoMudar={(v) => mudarGeral('tipo', v)}
            />
          )}
        </div>
      </div>

      {avisos.length > 0 && (
        <p className="aviso">
          Mostrando só títulos com{' '}
          {avisos.map((a, i) => (
            <span key={a.chave}>
              {i > 0 && ' e '}
              <strong>{a.texto}</strong>{' '}
              <button type="button" className="botao-link" onClick={() => mudarGeral(a.chave, '')}>
                (remover)
              </button>
            </span>
          ))}
        </p>
      )}

      <div className="abas" role="tablist" aria-label="Seções de contas a receber" onKeyDown={teclaAba}>
        {abas.map((a) => (
          <button
            key={a.valor}
            ref={(el) => {
              refsAbas.current[a.valor] = el
            }}
            type="button"
            role="tab"
            id={`${id}-aba-${a.valor}`}
            aria-controls={aba === a.valor ? `${id}-painel-${a.valor}` : undefined}
            aria-selected={aba === a.valor}
            tabIndex={aba === a.valor ? 0 : -1}
            className="aba"
            onClick={() => setAba(a.valor)}
          >
            {a.rotulo}
          </button>
        ))}
      </div>

      <div
        role="tabpanel"
        id={`${id}-painel-${aba}`}
        aria-labelledby={`${id}-aba-${aba}`}
        className="conteudo-aba"
      >
        {aba === 'geral' && (
          <>
            {resumo.estado === 'erro' && (
              <ErroComAcao texto="Não foi possível carregar o resumo" mensagem={resumo.mensagem} aoTentarDeNovo={tentarDeNovo} />
            )}
            {!r && resumo.estado === 'carregando' && (
              <p className="cartao" role="status" aria-busy="true">
                Carregando resumo…
              </p>
            )}
            {r && (
              <div
                className={resumo.estado === 'carregando' ? 'atualizando conteudo-aba' : 'conteudo-aba'}
                aria-busy={resumo.estado === 'carregando'}
              >
                <VisaoGeral
                  resumo={r}
                  mostrarEmpresas={variasEmpresas && !empresa}
                  mostrarFormas={!forma}
                  aoVerCliente={(nome) => verTitulos({ busca: nome })}
                  aoVerMes={verMes}
                  aoEscolherForma={(f) => mudarGeral('forma', f)}
                  aoEscolherEmpresa={(e) => mudarGeral('empresa', e)}
                />
              </div>
            )}
          </>
        )}
        {aba === 'titulos' && (
          <Titulos
            gerais={gerais}
            filtro={filtroTitulos}
            aoMudarFiltro={setFiltroTitulos}
            mostrarEmpresa={variasEmpresas && !empresa}
            tentativa={tentativa}
            aoTentarDeNovo={tentarDeNovo}
            aoAbrirTitulo={setTituloAberto}
          />
        )}
        {aba === 'recebimentos' && (
          <Recebimentos
            gerais={gerais}
            periodo={periodo}
            aoMudarPeriodo={setPeriodo}
            mostrarFormas={!forma}
            mostrarEmpresa={variasEmpresas && !empresa}
            tentativa={tentativa}
            aoTentarDeNovo={tentarDeNovo}
            aoAbrirTitulo={setTituloAberto}
            aoEscolherForma={(f) => mudarGeral('forma', f)}
          />
        )}
      </div>

      <DetalheTitulo id={tituloAberto} aoFechar={() => setTituloAberto(null)} />
    </section>
  )
}

type PropsSeletor = {
  id: string
  rotulo: string
  todos: string
  valor: string
  opcoes: { valor: string; rotulo: string }[]
  aoMudar: (v: string) => void
}

function Seletor({ id, rotulo, todos, valor, opcoes, aoMudar }: PropsSeletor) {
  return (
    <div className="campo campo-inline">
      <label htmlFor={id}>{rotulo}</label>
      <select id={id} value={valor} onChange={(e) => aoMudar(e.target.value)}>
        <option value="">{todos}</option>
        {opcoes.map((o) => (
          <option key={o.valor} value={o.valor}>
            {o.rotulo}
          </option>
        ))}
      </select>
    </div>
  )
}
