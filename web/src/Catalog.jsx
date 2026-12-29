import { useState } from 'react'

const levels = ['Sold out', 'Low stock', 'In stock']
function level(p) {
  return levels[!p.stock ? 0 : p.stock <= p.threshold ? 1 : 2]
}

function ProductCard({ product: p, money, edit, change, quantity, favourite, busy }) {
  return <article>
    <button className="star" disabled={busy} aria-label={'Favourite '+p.name} aria-pressed={!!p.favourite} onClick={()=>favourite(p)}>{p.favourite?'★':'☆'}</button>
    <div className="photo">
      {p.photo ? <img src={`/products/${p.sku}.png`} alt="" /> : <span>{p.name.slice(0,2).toUpperCase()}</span>}
    </div>
    <div className="row">
      <small>{p.sku} · {p.category}</small>
      {edit && <button className="edit" aria-label={'Edit '+p.name} onClick={()=>edit(p)}>Edit</button>}
    </div>
    <h3>{p.name}</h3>
    <div className="row">
      <span>{p.stock} × {p.unit}</span>
      <small className={p.stock > p.threshold ? 'ok':'low'}>{level(p)}</small>
    </div>
    <div className="row">
      <strong>{p.discount>0 && <small><s>{money(p.basePrice)}</s> −{p.discount}%</small>}{money(p.price)}</strong>
      <button className="tint" disabled={busy || quantity >= p.stock} onClick={()=>change(p,1)}>＋ Add</button>
    </div>
  </article>
}

export function Catalog({products, categories, cart, ...actions}) {
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('')
  const [availability, setAvailability] = useState('')
  const filtered = products.filter(p =>
    (p.sku+' '+p.name).toLowerCase().includes(search.trim().toLowerCase())
    && (!category || p.category === category)
    && (!availability || level(p) === availability))
  return <>
    <section id="filters">
      <input id="search" type="search" aria-label="Search by name or SKU" placeholder="Search by name or SKU"
        value={search} onChange={e=>setSearch(e.target.value)} />
      <select id="category" aria-label="Category" value={category} onChange={e=>setCategory(e.target.value)}>
        <option value="">All categories</option>
        {categories.map(c=><option key={c}>{c}</option>)}
      </select>
      <select id="availability" aria-label="Availability" value={availability} onChange={e=>setAvailability(e.target.value)}>
        <option value="">All stock levels</option>
        {levels.map(l=><option key={l}>{l}</option>)}
      </select>
    </section>
    <p>{filtered.length} of {products.length} products</p>
    <div className="grid">
      {filtered.map(p=><ProductCard key={p.sku} product={p} quantity={cart.get(p.sku)?.qty || 0} {...actions}/>)}
      {!filtered.length && <p>No products match these filters.</p>}
    </div>
  </>
}
