const money = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const integer = new Intl.NumberFormat('en-US')
const dateTime = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeStyle: 'short' })

export const formatMoney = (value: number) => money.format(value)
export const formatNumber = (value: number) => integer.format(value)
/** Shows a UTC timestamp in the visitor's time zone. */
export const formatDate = (value: string) => dateTime.format(new Date(value))
