import { useEffect, useState } from 'react'
import { api, mensagemDeErro, type DetalheTitulo as Detalhe } from '../../api'
import { Dialogo } from '../../componentes/Dialogo'
import { formatarData, formatarDataHora, formatarMoeda, mascararCnpj } from '../../formatos'
import { ErroComAcao, formatarDocumento, rotuloTipo, SituacaoTitulo, type Estado } from './comum'

type Props = { id: number | null; aoFechar: () => void }

export function DetalheTitulo({ id, aoFechar }: Props) {
  return (
    <Dialogo aberto={id !== null} titulo="Detalhe do título" aoFechar={aoFechar} largo>
      {id !== null && <Conteudo key={id} id={id} />}
    </Dialogo>
  )
}

function Conteudo({ id }: { id: number }) {
  const [estado, setEstado] = useState<Estado<Detalhe>>({ estado: 'carregando' })
  const [tentativa, setTentativa] = useState(0)

  useEffect(() => {
    const c = new AbortController()
    setEstado({ estado: 'carregando' })
    api<Detalhe>(`/receber/titulos/${id}`, { sinal: c.signal })
      .then((dados) => setEstado({ estado: 'pronto', dados }))
      .catch((e) => {
        if (!(e instanceof DOMException)) setEstado({ estado: 'erro', mensagem: mensagemDeErro(e) })
      })
    return () => c.abort()
  }, [id, tentativa])

  if (estado.estado === 'erro')
    return (
      <div className="dialogo-corpo">
        <ErroComAcao
          texto="Não foi possível carregar o título"
          mensagem={estado.mensagem}
          aoTentarDeNovo={() => setTentativa((t) => t + 1)}
        />
      </div>
    )
  if (estado.estado === 'carregando' || !estado.dados)
    return (
      <div className="dialogo-corpo">
        <p role="status" aria-busy="true" className="discreto">
          Carregando título…
        </p>
      </div>
    )

  const { titulo: t, baixas, totalRecebido, totalEstornado } = estado.dados
  const cheque = /cheque/i.test(t.formaPagamento ?? '')
  const parcela =
    t.parcelaDescricao ?? (t.parcela != null ? `${t.parcela}/${t.quantidadeParcela ?? '?'}` : null)

  return (
    <div className="dialogo-corpo">
      <div className="detalhe-topo">
        <div className="detalhe-cliente">
          <strong>{t.cliente ?? '(sem cliente)'}</strong>
          {t.descricao && <span className="discreto">{t.descricao}</span>}
        </div>
        <div className="detalhe-saldo">
          <span className="discreto texto-pequeno">Saldo</span>
          <strong>{formatarMoeda(t.saldo)}</strong>
          <SituacaoTitulo status={t.status} diasAtraso={t.diasAtraso} />
        </div>
      </div>

      <dl className="detalhe-dados">
        <Item rotulo={cheque ? 'Nº do cheque' : 'Documento'} valor={formatarDocumento(t.documento, t.formaPagamento)} />
        <Item rotulo="Parcela" valor={parcela ?? '—'} />
        <Item rotulo="Valor original" valor={formatarMoeda(t.valor)} />
        <Item rotulo="Forma de pagamento" valor={t.formaPagamento ?? '—'} />
        <Item rotulo="Emissão" valor={formatarData(t.emissao)} />
        <Item rotulo="Vencimento" valor={formatarData(t.vencimento)} />
        <Item rotulo="Tipo" valor={rotuloTipo(t.tipo)} />
        <Item rotulo="Situação no ERP" valor={t.statusOriginal ?? '—'} />
        <Item rotulo="Empresa" valor={`${t.empresaNome} · ${mascararCnpj(t.empresaCnpj)}`} />
        <Item rotulo="Código no ERP" valor={t.idNexus != null ? String(t.idNexus) : '—'} />
        {t.idImpressao && <Item rotulo="Nº de impressão" valor={t.idImpressao} />}
        <Item rotulo="Sincronizado em" valor={formatarDataHora(t.sincronizadoEm)} />
      </dl>

      <section aria-labelledby="titulo-baixas">
        <h3 id="titulo-baixas" className="detalhe-subtitulo">
          Recebimentos e estornos
        </h3>
        {baixas.length === 0 ? (
          <p className="discreto">Nenhum recebimento registrado para este título.</p>
        ) : (
          <>
            <div className="tabela-rolagem">
              <table className="tabela">
                <thead>
                  <tr>
                    <th scope="col">Data</th>
                    <th scope="col" className="numero">
                      Valor
                    </th>
                    <th scope="col" className="numero">
                      Juros + multa
                    </th>
                    <th scope="col" className="numero">
                      Desconto
                    </th>
                    <th scope="col" className="numero">
                      Total
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {baixas.map((b) => {
                    const total = b.total ?? b.valor ?? 0
                    const estorno = total < 0
                    const acrescimo = (b.juros ?? 0) + (b.multa ?? 0)
                    return (
                      <tr key={b.sequencia} className={estorno ? 'linha-estorno' : undefined}>
                        <td className="sem-quebra">
                          {formatarData(b.data)}
                          {estorno && <span className="selo selo-erro">{cheque ? 'Devolvido' : 'Estorno'}</span>}
                        </td>
                        <td className="numero">{formatarMoeda(b.valor)}</td>
                        <td className="numero">{acrescimo ? formatarMoeda(acrescimo) : '—'}</td>
                        <td className="numero">{b.desconto ? formatarMoeda(b.desconto) : '—'}</td>
                        <td className={`numero${estorno ? ' texto-erro' : ''}`}>{formatarMoeda(total)}</td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <p className="detalhe-totais">
              <span>
                Recebido: <strong>{formatarMoeda(totalRecebido)}</strong>
              </span>
              {totalEstornado !== 0 && (
                <span className="texto-erro">
                  {cheque ? 'Devolvido' : 'Estornado'}: <strong>{formatarMoeda(totalEstornado)}</strong>
                </span>
              )}
              <span>
                Líquido: <strong>{formatarMoeda(totalRecebido + totalEstornado)}</strong>
              </span>
            </p>
          </>
        )}
      </section>
    </div>
  )
}

function Item({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div>
      <dt>{rotulo}</dt>
      <dd>{valor}</dd>
    </div>
  )
}
