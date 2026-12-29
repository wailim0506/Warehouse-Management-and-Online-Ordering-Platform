import { DatabaseSync } from 'node:sqlite'
import { readFileSync, mkdirSync } from 'node:fs'
import { join } from 'node:path'

import { operations, migrate, check } from './operations.mjs'
import { salePrice } from './workflows.mjs'
export { InputError } from './operations.mjs'

export function validSku(s) {
  return typeof s === 'string' && /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/.test(s)
    && !/^(placeholder|con|prn|aux|nul|com\d|lpt\d)$/i.test(s)
}
function count(n) {
  return Number.isSafeInteger(n) && n >= 0 && n <= 1000000
}
function product(p) {
  check(validSku(p?.sku), 'Use a unique SKU with letters, digits, underscores or hyphens.')
  for (const key of ['name', 'category', 'unit']) {
    check(typeof p[key] === 'string' && p[key].trim() && p[key].length <= 80, 'Check ' + key)
  }
  check(count(p.stock) && count(p.threshold), 'Stock and threshold must be whole numbers up to one million.')
  check(Number.isSafeInteger(p.price) && p.price >= 0 && p.price <= 100000000,
    'Enter a price between 0 and 1,000,000.')
  return [p.sku, p.name.trim(), p.category.trim(), p.unit.trim(), p.stock, p.threshold, p.price]
}

export function openStore(root) {
  const read = file => JSON.parse(readFileSync(join(root, file), 'utf8'))
  const brand = read('brand.json')
  check(['company','system','invoiceName'].every(k => typeof brand[k] === 'string' && brand[k].trim())
    && /^#[a-f\d]{6}$/i.test(brand.accent) && /^[A-Z]{3}$/.test(brand.currency)
    && Intl.supportedValuesOf('currency').includes(brand.currency)
    && new Intl.NumberFormat('en',{style:'currency',currency:brand.currency}).resolvedOptions().maximumFractionDigits === 2,
    'Check brand.json names, accent and two-decimal currency.')
  const dir = join(root, '.warehouse')
  mkdirSync(dir, {recursive:true})
  const db = new DatabaseSync(join(dir, 'inventory.sqlite'))
  function atomic(fn) {
    db.exec('BEGIN IMMEDIATE')
    try {
      const result = fn()
      db.exec('COMMIT')
      return result
    } catch (e) {
      db.exec('ROLLBACK')
      throw e
    }
  }
  try {
    atomic(() => {
      db.exec(`CREATE TABLE IF NOT EXISTS settings(currency TEXT);
        CREATE TABLE IF NOT EXISTS products(sku TEXT PRIMARY KEY COLLATE NOCASE, name TEXT,
          category TEXT, unit TEXT, stock INTEGER, threshold INTEGER, price INTEGER, revision INTEGER DEFAULT 1);
        CREATE TABLE IF NOT EXISTS orders(id INTEGER PRIMARY KEY, created TEXT, total INTEGER, items TEXT)`)
      migrate(db)
      const config = db.prepare('SELECT currency FROM settings').get()
      if (config) return check(config.currency === brand.currency, 'Use a new catalog folder to change currency.')
      const seed = read('sample.json')
      check(Array.isArray(seed), 'Expected a list in sample.json.')
      for (const p of seed) insert(p)
      db.prepare('INSERT INTO settings VALUES (?)').run(brand.currency)
    })
  } catch (e) {
    db.close()
    throw e
  }
  function insert(p) {
    const result = db.prepare(`INSERT OR IGNORE INTO products
      (sku,name,category,unit,stock,threshold,price) VALUES (?,?,?,?,?,?,?)`).run(...product(p))
    check(result.changes, 'SKU already exists.')
  }
  function save(p) {
    if (p?.revision === undefined) return insert(p)
    const [sku,...fields] = product(p)
    check(Number.isSafeInteger(p.revision) && db.prepare(`UPDATE products SET name=?, category=?, unit=?,
      stock=?, threshold=?, price=?, revision=revision+1 WHERE sku=? AND revision=?`)
      .run(...fields,sku,p.revision).changes, 'Product changed. Refresh and try again.')
  }
  const ops = operations(db)
  function order(request,user) {
    const lines=Array.isArray(request) ? request : request?.lines
    check(Array.isArray(lines) && lines.length && lines.length <= 100, 'Choose 1–100 items.')
    atomic(() => {
      const customer=user?.role==="C" ? user : request.customer ? ops.contact(request.customer,'Customer') : null
      let total = 0
      const items = lines.map(line => {
        check(validSku(line?.sku) && count(line.qty) && line.qty && Number.isSafeInteger(line.revision), 'Invalid order line.')
        const p = db.prepare('SELECT * FROM products WHERE sku=?').get(line.sku)
        check(p && p.listed && p.revision === line.revision && p.stock >= line.qty, 'Stock or product changed. Review the order.')
        p.price = salePrice(p)
        total += p.price * line.qty
        check(Number.isSafeInteger(total), 'Order total too large.')
        db.prepare('UPDATE products SET stock=stock-?,revision=revision+1 WHERE sku=?').run(line.qty,p.sku)
        return {sku:p.sku,name:p.name,unit:p.unit,price:p.price,qty:line.qty}
      })
      const result=db.prepare('INSERT INTO orders(created,total,items,customer,address,owner) VALUES (?,?,?,?,?,?)')
        .run(new Date().toISOString(),total,JSON.stringify(items),customer?.name || '',customer?.address || '',customer?.account || null)
      ops.event(result.lastInsertRowid,'Pending')
    })
  }
  return {
    update: (data,user)=>atomic(()=>ops.update(data,user)),
    save, order, close: () => db.close(),
    snapshot: user => ({
      ...ops.snapshot(),
      brand: {invoiceName:brand.invoiceName,address:brand.address,contact:brand.contact,company:brand.company,system:brand.system,currency:brand.currency,accent:brand.accent},
      products: user?.role==='C' ? db.prepare(`SELECT p.*, EXISTS(SELECT 1 FROM favourites f WHERE f.sku=p.sku AND f.account=?) AS favourite
        FROM products p WHERE listed=1 ORDER BY sku`).all(user.account) : db.prepare('SELECT * FROM products ORDER BY sku').all(),
      orders: db.prepare('SELECT * FROM orders ORDER BY id DESC').all().map(o => ({...o,items:JSON.parse(o.items)}))
    })
  }
}
