const dataHora = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  dateStyle: 'short',
  timeStyle: 'short',
})

export function formatarDataHora(iso: string | null | undefined): string {
  if (!iso) return '—'
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? '—' : dataHora.format(d)
}

export function apenasDigitos(valor: string): string {
  return valor.replace(/\D/g, '')
}

export function mascararCnpj(valor: string): string {
  const d = apenasDigitos(valor).slice(0, 14)
  return d
    .replace(/^(\d{2})(\d)/, '$1.$2')
    .replace(/^(\d{2})\.(\d{3})(\d)/, '$1.$2.$3')
    .replace(/\.(\d{3})(\d)/, '.$1/$2')
    .replace(/(\d{4})(\d)/, '$1-$2')
}

export function cnpjValido(valor: string): boolean {
  const c = apenasDigitos(valor)
  if (c.length !== 14 || /^(\d)\1+$/.test(c)) return false
  const digito = (base: string, pesos: number[]) => {
    const soma = pesos.reduce((s, p, i) => s + Number(base[i]) * p, 0)
    const resto = soma % 11
    return resto < 2 ? 0 : 11 - resto
  }
  const p1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]
  const p2 = [6, ...p1]
  return digito(c, p1) === Number(c[12]) && digito(c, p2) === Number(c[13])
}

const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const moedaCompacta = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL', notation: 'compact', maximumFractionDigits: 1 })
const inteiro = new Intl.NumberFormat('pt-BR')
const percentual = new Intl.NumberFormat('pt-BR', { style: 'percent', maximumFractionDigits: 1 })

export const formatarMoeda = (v: number | null | undefined) => (v == null ? '—' : moeda.format(v))
export const formatarMoedaCompacta = (v: number) => moedaCompacta.format(v)
export const formatarInteiro = (v: number) => inteiro.format(v)
export const formatarPercentual = (v: number) => percentual.format(v)

export function formatarData(iso: string | null | undefined): string {
  if (!iso) return '—'
  const [a, m, d] = iso.slice(0, 10).split('-')
  return a && m && d ? `${d}/${m}/${a}` : '—'
}

const mesLongo = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const mesCurto = new Intl.DateTimeFormat('pt-BR', { month: 'short', year: 'numeric', timeZone: 'UTC' })

function dataDoMes(mes: string): Date | null {
  const [a, m] = mes.split('-').map(Number)
  return a && m ? new Date(Date.UTC(a, m - 1, 1)) : null
}

export function formatarMes(mes: string | null | undefined, longo = false): string {
  if (!mes) return 'Sem vencimento'
  const d = dataDoMes(mes)
  if (!d) return mes
  const t = (longo ? mesLongo : mesCurto).format(d).replace('.', '')
  return t.charAt(0).toUpperCase() + t.slice(1)
}

