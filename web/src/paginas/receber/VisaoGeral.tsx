import type { FaixaAtraso, GrupoSaldo, ResumoReceber } from '../../api'
import { formatarInteiro, formatarMes, formatarMoeda, formatarPercentual } from '../../formatos'
import { TabelaGrupos } from './comum'

const rotulosFaixa: Record<FaixaAtraso['faixa'], string> = {
  A_VENCER: 'A vencer',
  '1_30': '1 a 30 dias',
  '31_60': '31 a 60 dias',
  '61_90': '61 a 90 dias',
  MAIS_90: 'Mais de 90 dias',
}

type Props = {
  resumo: ResumoReceber
  mostrarEmpresas: boolean
  mostrarFormas: boolean
  aoVerCliente: (nome: string) => void
  aoVerMes: (mes: string) => void
  aoEscolherForma: (forma: string) => void
  aoEscolherEmpresa: (id: string) => void
}

export function VisaoGeral(p: Props) {
  const r = p.resumo
  return (
    <>
      <Indicadores resumo={r} />
      <div className="grade-2">
        <Faixas faixas={r.faixas} />
        <Devedores devedores={r.maioresDevedores} aoVerCliente={p.aoVerCliente} />
      </div>
      <TabelaGrupos
        titulo="Saldo em aberto por mês de vencimento"
        legenda="Saldo em aberto agrupado pelo mês de vencimento"
        grupos={r.porMes}
        rotuloColuna="Mês"
        rotuloSaldo="Em aberto"
        rotuloVencido="Vencido"
        rotuloQuantidade="Títulos"
        formatarRotulo={(g: GrupoSaldo) => formatarMes(g.chave || null, true)}
        aoEscolher={(g) => g.chave && p.aoVerMes(g.chave)}
        descreverAcao={(m) => `Ver títulos com vencimento em ${m}`}
        vazio="Nenhum título em aberto."
        vencidoAlerta
      />
      <div className="grade-2">
        {p.mostrarFormas && (
          <TabelaGrupos
            titulo="Em aberto por forma de pagamento"
            legenda="Saldo em aberto por forma de pagamento"
            grupos={r.porForma}
            rotuloColuna="Forma"
            rotuloSaldo="Em aberto"
            rotuloVencido="Vencido"
            rotuloQuantidade="Títulos"
            aoEscolher={(g) => g.chave && p.aoEscolherForma(g.chave)}
            descreverAcao={(f) => `Filtrar pela forma de pagamento ${f}`}
            vazio="Nenhum título em aberto."
            vencidoAlerta
          />
        )}
        {p.mostrarEmpresas && (
          <TabelaGrupos
            titulo="Em aberto por empresa"
            legenda="Saldo em aberto por empresa"
            grupos={r.porEmpresa}
            rotuloColuna="Empresa"
            rotuloSaldo="Em aberto"
            rotuloVencido="Vencido"
            rotuloQuantidade="Títulos"
            aoEscolher={(g) => p.aoEscolherEmpresa(g.chave)}
            descreverAcao={(e) => `Filtrar pela empresa ${e}`}
            vazio="Nenhum título em aberto."
            vencidoAlerta
          />
        )}
      </div>
    </>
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
      {faixas.length === 0 ? (
        <p className="discreto">Nenhum título em aberto.</p>
      ) : (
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
      )}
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
