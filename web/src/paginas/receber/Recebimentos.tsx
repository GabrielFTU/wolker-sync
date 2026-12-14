import { useEffect, useId, useState } from 'react'
import { api, mensagemDeErro, type Recebimentos as DadosRecebimentos } from '../../api'
import { formatarData, formatarInteiro, formatarMes, formatarMoeda } from '../../formatos'
import { ErroComAcao, formatarDocumento, parametrosGerais, rotuloStatus, TabelaGrupos, type Estado, type FiltrosGerais } from './comum'

export type Periodo = { de: string; ate: string }

type Props = {
  gerais: FiltrosGerais
  periodo: Periodo
  aoMudarPeriodo: (p: Periodo) => void
  mostrarFormas: boolean
  mostrarEmpresa: boolean
  tentativa: number
  aoTentarDeNovo: () => void
  aoAbrirTitulo: (id: number) => void
  aoEscolherForma: (forma: string) => void
}

export function Recebimentos(p: Props) {
  const [estado, setEstado] = useState<Estado<DadosRecebimentos>>({ estado: 'carregando' })
  const { empresa, forma, tipo } = p.gerais
  const { de, ate } = p.periodo
  const periodoValido = Boolean(de && ate && de <= ate)
  const id = useId()

  useEffect(() => {
    if (!periodoValido) return
    const c = new AbortController()
    setEstado((t) => ({ estado: 'carregando', dados: t.dados }))
    api<DadosRecebimentos>(`/receber/recebimentos?${parametrosGerais({ empresa, forma, tipo }, { de, ate })}`, { sinal: c.signal })
      .then((dados) => setEstado({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setEstado((t) => ({ estado: 'erro', mensagem: mensagemDeErro(e), dados: t.dados }))
      })
    return () => c.abort()
  }, [empresa, forma, tipo, de, ate, periodoValido, p.tentativa])

  const cheque = /cheque/i.test(forma)
  const d = estado.dados
  const carregando = estado.estado === 'carregando'

  return (
    <>
      <section className="cartao" aria-labelledby={`${id}-titulo`}>
        <h2 id={`${id}-titulo`}>Recebido no período</h2>
        <div className="filtros">
          <fieldset className="periodo">
            <legend>Data do recebimento</legend>
            <div className="campo">
              <label htmlFor={`${id}-de`}>De</label>
              <input
                id={`${id}-de`}
                type="date"
                required
                value={de}
                max={ate || undefined}
                onChange={(e) => p.aoMudarPeriodo({ de: e.target.value, ate })}
              />
            </div>
            <div className="campo">
              <label htmlFor={`${id}-ate`}>Até</label>
              <input
                id={`${id}-ate`}
                type="date"
                required
                value={ate}
                min={de || undefined}
                onChange={(e) => p.aoMudarPeriodo({ de, ate: e.target.value })}
              />
            </div>
          </fieldset>
          <AtalhosPeriodo aoEscolher={p.aoMudarPeriodo} />
        </div>
        {!periodoValido && (
          <p className="campo-erro" role="alert">
            Informe as duas datas, com a inicial antes da final.
          </p>
        )}
        <p className="discreto texto-pequeno">
          Considera a data de cada baixa registrada no ERP. Valores negativos são estornos
          {cheque ? ' (cheques devolvidos)' : ''} e são descontados do líquido.
        </p>
      </section>

      {periodoValido && !d && estado.estado === 'erro' && (
        <ErroComAcao texto="Não foi possível carregar os recebimentos" mensagem={estado.mensagem} aoTentarDeNovo={p.aoTentarDeNovo} />
      )}
      {periodoValido && !d && carregando && (
        <p className="cartao" role="status" aria-busy="true">
          Carregando recebimentos…
        </p>
      )}

      {d && (
        <div className={carregando ? 'atualizando conteudo-aba' : 'conteudo-aba'} aria-busy={carregando}>
          {estado.estado === 'erro' && (
            <ErroComAcao texto="Não foi possível atualizar" mensagem={estado.mensagem} aoTentarDeNovo={p.aoTentarDeNovo} />
          )}
          <ul className="indicadores" aria-label="Totais do período">
            <li className="indicador">
              <span className="indicador-rotulo">Recebido</span>
              <span className="indicador-valor">{formatarMoeda(d.totais.recebidoBruto)}</span>
              <span className="indicador-detalhe">{formatarInteiro(d.totais.qtdRecebimentos)} baixas</span>
            </li>
            <li className={`indicador${d.totais.qtdEstornos > 0 ? ' indicador-alerta' : ''}`}>
              <span className="indicador-rotulo">{cheque ? 'Cheques devolvidos' : 'Estornos'}</span>
              <span className="indicador-valor">{formatarMoeda(d.totais.estornos)}</span>
              <span className="indicador-detalhe">{formatarInteiro(d.totais.qtdEstornos)} lançamentos</span>
            </li>
            <li className="indicador">
              <span className="indicador-rotulo">Líquido</span>
              <span className="indicador-valor">{formatarMoeda(d.totais.liquido)}</span>
              <span className="indicador-detalhe">
                {formatarData(d.de)} a {formatarData(d.ate)}
              </span>
            </li>
          </ul>

          <div className="grade-2">
            <TabelaGrupos
              titulo="Por mês"
              legenda="Recebimentos líquidos por mês"
              grupos={d.porMes}
              rotuloColuna="Mês"
              rotuloSaldo="Líquido"
              rotuloVencido={cheque ? 'Devolvidos' : 'Estornos'}
              rotuloQuantidade="Baixas"
              formatarRotulo={(g) => formatarMes(g.chave || null, true)}
              vazio="Nenhum recebimento no período."
              vencidoAlerta
            />
            {p.mostrarFormas && (
              <TabelaGrupos
                titulo="Por forma de pagamento"
                legenda="Recebimentos líquidos por forma de pagamento"
                grupos={d.porForma}
                rotuloColuna="Forma"
                rotuloSaldo="Líquido"
                rotuloVencido="Estornos"
                rotuloQuantidade="Baixas"
                aoEscolher={(g) => g.chave && p.aoEscolherForma(g.chave)}
                descreverAcao={(f) => `Filtrar pela forma de pagamento ${f}`}
                vazio="Nenhum recebimento no período."
                vencidoAlerta
              />
            )}
          </div>

          <section className="cartao" aria-labelledby={`${id}-estornos`}>
            <h2 id={`${id}-estornos`}>{cheque ? 'Cheques devolvidos no período' : 'Estornos no período'}</h2>
            {d.estornos.length === 0 ? (
              <p className="discreto">{cheque ? 'Nenhum cheque devolvido no período.' : 'Nenhum estorno no período.'}</p>
            ) : (
              <>
                {d.estornos.length >= 300 && (
                  <p className="aviso">Mostrando os 300 mais recentes. Reduza o período para ver todos.</p>
                )}
                <div className="tabela-rolagem">
                  <table className="tabela">
                    <thead>
                      <tr>
                        <th scope="col">Data</th>
                        <th scope="col">Cliente</th>
                        <th scope="col">{cheque ? 'Nº do cheque' : 'Documento'}</th>
                        {p.mostrarFormas && <th scope="col">Forma</th>}
                        {p.mostrarEmpresa && <th scope="col">Empresa</th>}
                        <th scope="col" className="numero">
                          Estornado
                        </th>
                        <th scope="col" className="numero">
                          Saldo atual
                        </th>
                        <th scope="col">Situação</th>
                      </tr>
                    </thead>
                    <tbody>
                      {d.estornos.map((e, i) => {
                        const doc = formatarDocumento(e.documento, e.formaPagamento)
                        return (
                          <tr key={`${e.tituloId}-${e.data}-${i}`}>
                            <td className="sem-quebra">{formatarData(e.data)}</td>
                            <td className="celula-texto">
                              <button
                                type="button"
                                className="botao-link"
                                onClick={() => p.aoAbrirTitulo(e.tituloId)}
                                aria-label={`Ver detalhes do título ${doc} de ${e.cliente ?? 'cliente não informado'}`}
                              >
                                {e.cliente ?? '(sem cliente)'}
                              </button>
                            </td>
                            <td className="sem-quebra">
                              {doc}
                              {e.parcela && <span className="discreto"> · {e.parcela}</span>}
                            </td>
                            {p.mostrarFormas && <td className="sem-quebra">{e.formaPagamento ?? '—'}</td>}
                            {p.mostrarEmpresa && <td className="celula-texto">{e.empresaNome}</td>}
                            <td className="numero texto-erro">{formatarMoeda(e.valor)}</td>
                            <td className="numero">{formatarMoeda(e.saldo)}</td>
                            <td className="sem-quebra">{rotuloStatus(e.status)}</td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </section>
        </div>
      )}
    </>
  )
}

function AtalhosPeriodo({ aoEscolher }: { aoEscolher: (p: Periodo) => void }) {
  const hoje = hojeISO()
  const [a, m] = hoje.split('-').map(Number)
  const opcoes: { rotulo: string; periodo: Periodo }[] = [
    { rotulo: 'Este mês', periodo: { de: isoData(a, m, 1), ate: hoje } },
    { rotulo: 'Mês passado', periodo: { de: isoData(a, m - 1, 1), ate: isoData(a, m, 0) } },
    { rotulo: 'Últimos 90 dias', periodo: { de: somarDias(hoje, -89), ate: hoje } },
    { rotulo: 'Este ano', periodo: { de: isoData(a, 1, 1), ate: hoje } },
  ]
  return (
    <div className="atalhos" role="group" aria-label="Períodos rápidos">
      {opcoes.map((o) => (
        <button key={o.rotulo} type="button" className="botao botao-secundario botao-pequeno" onClick={() => aoEscolher(o.periodo)}>
          {o.rotulo}
        </button>
      ))}
    </div>
  )
}

export function hojeISO(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date())
}

export function isoData(ano: number, mes: number, dia: number): string {
  return new Date(Date.UTC(ano, mes - 1, dia)).toISOString().slice(0, 10)
}

function somarDias(iso: string, dias: number): string {
  const d = new Date(`${iso}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + dias)
  return d.toISOString().slice(0, 10)
}

export function periodoMesAtual(): Periodo {
  const hoje = hojeISO()
  const [a, m] = hoje.split('-').map(Number)
  return { de: isoData(a, m, 1), ate: hoje }
}
