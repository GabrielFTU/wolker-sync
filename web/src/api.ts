export class ErroApi extends Error {
  constructor(public status: number, mensagem: string) {
    super(mensagem)
  }
}

export const EVENTO_SESSAO_EXPIRADA = 'elite:sessao-expirada'

type Opcoes = { metodo?: 'GET' | 'POST' | 'PUT'; corpo?: unknown; sinal?: AbortSignal }

export async function api<T>(caminho: string, { metodo = 'GET', corpo, sinal }: Opcoes = {}): Promise<T> {
  const cabecalhos: Record<string, string> = { Accept: 'application/json', 'X-Elite': '1' }
  if (corpo !== undefined) cabecalhos['Content-Type'] = 'application/json'

  let resposta: Response
  try {
    resposta = await fetch('/api' + caminho, {
      method: metodo,
      headers: cabecalhos,
      body: corpo === undefined ? undefined : JSON.stringify(corpo),
      credentials: 'same-origin',
      signal: sinal,
    })
  } catch (e) {
    if (e instanceof DOMException && e.name === 'AbortError') throw e
    throw new ErroApi(0, 'Sem conexão com o servidor. Verifique a rede e tente de novo.')
  }

  if (resposta.status === 204) return undefined as T

  let dados: unknown = null
  try {
    dados = await resposta.json()
  } catch {
    dados = null
  }

  if (!resposta.ok) {
    if (resposta.status === 401 && caminho !== '/auth/login') {
      window.dispatchEvent(new Event(EVENTO_SESSAO_EXPIRADA))
    }
    const mensagem =
      dados && typeof dados === 'object' && 'mensagem' in dados && typeof dados.mensagem === 'string'
        ? dados.mensagem
        : `O servidor respondeu com erro ${resposta.status}.`
    throw new ErroApi(resposta.status, mensagem)
  }
  return dados as T
}

export function mensagemDeErro(e: unknown): string {
  if (e instanceof ErroApi) return e.message
  return 'Algo deu errado. Tente de novo.'
}

export type Usuario = { id: number; nome: string; email: string; perfil: 'admin' | 'financeiro' | 'leitura' }

export type Sincronizacao = {
  tipo: 'carga_inicial' | 'incremental' | 'completa' | 'teste'
  status: 'executando' | 'ok' | 'erro' | 'cancelado'
  inicio: string
  fim: string | null
  erro: string | null
}

export type Empresa = {
  id: number
  cnpj: string
  cnpjFormatado: string
  nome: string
  ativo: boolean
  tokenFinal: string | null
  tokenAtualizadoEm: string | null
  ultimoTesteEm: string | null
  ultimoTesteOk: boolean | null
  ultimoTesteMensagem: string | null
  ultimaSincronizacao: Sincronizacao | null
  cargaInicial: { mesesOk: number; mesesErro: number; mesesTotal: number }
}

export type EmpresaOpcao = { id: number; nome: string }


export type FaixaAtraso = { faixa: 'A_VENCER' | '1_30' | '31_60' | '61_90' | 'MAIS_90'; saldo: number; quantidade: number }

export type GrupoSaldo = { chave: string; rotulo: string; quantidade: number; saldo: number; vencido: number }

export type ResumoReceber = {
  totais: {
    hoje: string
    totalAberto: number
    qtdAberto: number
    vencido: number
    qtdVencido: number
    aVencer: number
    qtdAVencer: number
    proximos7Dias: number
    qtdProximos7Dias: number
  }
  faixas: FaixaAtraso[]
  maioresDevedores: { nome: string; quantidade: number; aberto: number; vencido: number; maiorAtraso: number | null }[]
  porForma: GrupoSaldo[]
  porEmpresa: GrupoSaldo[]
  porMes: GrupoSaldo[]
  ultimaSincronizacao: string | null
}

export type TituloReceber = {
  id: number
  empresaId: number
  empresaNome: string
  cliente: string | null
  descricao: string | null
  documento: string | null
  parcela: string | null
  formaPagamento: string | null
  tipo: string | null
  status: string | null
  emissao: string | null
  vencimento: string | null
  mesVencimento: string | null
  valor: number | null
  saldo: number
  diasAtraso: number | null
}

export type PaginaTitulos = {
  itens: TituloReceber[]
  total: number
  somaValor: number
  somaSaldo: number
  meses: { mes: string | null; quantidade: number; valor: number; saldo: number }[]
  pagina: number
  tamanho: number
}

export type DetalheTitulo = {
  titulo: {
    id: number
    empresaNome: string
    empresaCnpj: string
    contaUuid: string
    idNexus: number | null
    cliente: string | null
    descricao: string | null
    documento: string | null
    parcela: number | null
    quantidadeParcela: number | null
    parcelaDescricao: string | null
    formaPagamento: string | null
    idImpressao: string | null
    tipoOriginal: string | null
    tipo: string | null
    statusOriginal: string | null
    status: string | null
    emissao: string | null
    vencimento: string | null
    valor: number | null
    saldo: number
    diasAtraso: number | null
    sincronizadoEm: string
  }
  baixas: { sequencia: number; data: string | null; valor: number | null; multa: number | null; juros: number | null; desconto: number | null; total: number | null }[]
  totalRecebido: number
  totalEstornado: number
}

export type Recebimentos = {
  de: string
  ate: string
  totais: { recebidoBruto: number; qtdRecebimentos: number; estornos: number; qtdEstornos: number; liquido: number }
  porMes: GrupoSaldo[]
  porForma: GrupoSaldo[]
  estornos: {
    tituloId: number
    cliente: string | null
    documento: string | null
    parcela: string | null
    formaPagamento: string | null
    empresaNome: string
    data: string | null
    valor: number
    status: string | null
    saldo: number
  }[]
}
