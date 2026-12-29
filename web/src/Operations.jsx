import { useState } from 'react'
import { salePrice, nextStage, canCancel } from '../workflows.mjs'

const date = value => new Date(value).toLocaleString()
const plural = {Supplier:'Suppliers',Customer:'Customers',Staff:'Staff'}

export function Directory({editable,kind,contacts,open}) {
  const records=contacts.filter(c=>c.kind===kind)
  const edit=person=>open({id:'contact',title:(person?'Edit ':'New ')+kind.toLowerCase(),person,kind})
  return <>
    <div className="row"><p>{records.length} records</p>{editable && <button className="primary" onClick={()=>edit()}>＋ New {kind.toLowerCase()}</button>}</div>
    <div className="grid">{records.map(c=><article key={c.id}>
      <h3>{c.name}</h3><small>{c.contact}</small><span>{c.address}</span>
      {editable && <button onClick={()=>edit(c)}>Edit</button>}
    </article>)}</div>
    {!records.length && <p>{plural[kind]} added here will be available in {kind==='Staff'?'dispatch':kind==='Supplier'?'stock receipts':'the cart'}.</p>}
    {kind==='Staff' && <p>Staff records identify delivery assignees. They do not grant login access.</p>}
  </>
}

export function Stock({edit,products,contacts,receipts,open,money,listings}) {
  const [query,setQuery]=useState('')
  const [only,setOnly]=useState(false)
  const rows=products.filter(p=>(p.name+' '+p.sku).toLowerCase().includes(query.toLowerCase())
    && (!only || (listings ? !p.listed : p.stock<=p.threshold)))
  return <>
    <div className="tools">
      <input type="search" aria-label="Find product" placeholder="Name or SKU" value={query} onChange={e=>setQuery(e.target.value)}/>
      <label><input type="checkbox" checked={only} onChange={e=>setOnly(e.target.checked)}/> {listings?'Hidden only':'Low stock only'}</label>
    </div>
    <div className="sheet">{rows.map(p=><div className="record" key={p.sku}>
      <div><strong>{p.name}</strong><small>{p.sku} · {p.category}</small></div>
      {listings ? <>
        <div>{money(salePrice(p))}<small>{p.discount}% off · {p.listed?'Listed':'Hidden'}</small></div>
        <button onClick={()=>open({id:'listing',title:'Sales listing',p})}>Set discount</button>
      </> : <>
        <div>{p.stock} × {p.unit}<small>{contacts.find(c=>c.id===p.supplier)?.name || 'No supplier'} · Reorder at {p.threshold}</small></div>
        <div>{edit && <button onClick={()=>edit(p)}>Edit</button>}<button onClick={()=>open({id:'receive',title:'Receive stock',p})}>Receive</button></div>
      </>}
    </div>)}
    {!rows.length && <p>No matching products.</p>}</div>
    {!listings && <><h2>Receipt history</h2>{!receipts.length && <p>No deliveries received yet.</p>}
      {receipts.map(r=><div className="row" key={r.id}><p>{date(r.created)} · {r.supplier}</p><strong>{r.sku} +{r.qty}</strong></div>)}</>}
  </>
}

export function Fulfilment({can,session,orders,events,money,open,page}) {
  const [filter,setFilter]=useState('')
  const list=orders.filter(o=>(page!=='Invoices'||o.status!=='Cancelled') &&
    (page!=='Delivery'||['Ready to ship','Shipped','Delivered'].includes(o.status)) && (!filter || filter===o.status))
  return <>
    <div className="tools">
      <select aria-label="Order status" value={filter} onChange={e=>setFilter(e.target.value)}>
        <option value="">All statuses</option>
        {[...new Set(orders.map(o=>o.status))].map(s=><option key={s}>{s}</option>)}
      </select>
      <p>{list.length} orders</p>
    </div>
    {!list.length && <p>{page==='Delivery'?'Orders appear here when ready to ship.':'No matching orders.'}</p>}
    {list.map(o=>{
      const advance=nextStage(o.status)
      const show=(id,title)=>open({id,title,o})
      return <details key={o.id}>
        <summary>#{o.id} · {o.customer||'Walk-in'} · {money(o.total)} <span className="ok">{o.status}</span></summary>
        <p>{date(o.created)} {o.address}</p>
        <Lines o={o} money={money}/>
        {page!=='Invoices' && <div className="timeline">{events.filter(e=>e.orderId===o.id).map(e=>
          <small key={e.id}>{date(e.created)} · {e.status} {e.note}</small>)}</div>}
        <div className="tools">
          {advance && can('advance') && (!['MP02','MP06'].includes(session?.role) || ['Pending','Processing'].includes(o.status)) && page!=='Invoices' && <button className="primary" onClick={()=>show('advance','Mark as '+advance)}>Mark as {advance}</button>}
          {can('amend') && o.status==='Pending' && page==='Orders' && <button onClick={()=>show('amend','Edit quantities')}>Edit quantities</button>}
          {(!session || session.role==='C' || session.modules.includes('Invoices')) && o.status!=='Cancelled' && <button onClick={()=>show('invoice','Invoice #'+o.id)}>View invoice</button>}
          {can('feedback') && page==='Orders' && <button onClick={()=>show('feedback','Give feedback')}>Give feedback</button>}
          {can('cancel') && canCancel(o.status) && page==='Orders' && <button onClick={()=>show('cancel','Cancel order')}>Cancel order</button>}
        </div>
      </details>
    })}
  </>
}

function Lines({o,money}) {
  return o.items.map(p=><div className="row" key={p.sku}>
    <span>{p.name} · {p.qty} × {money(p.price)} / {p.unit}</span><strong>{money(p.qty*p.price)}</strong>
  </div>)
}

export function Feedback({reply,feedback,open}) {
  if (!feedback.length) return <p>Open an order and choose Give feedback to record a comment.</p>
  return feedback.map(f=><article key={f.id}>
    <small>Order #{f.orderId} · {date(f.created)}</small>
    <h3>{f.message}</h3>
    {f.reply ? <p>Response · {f.reply}</p> : reply && <button onClick={()=>open({id:'reply',title:'Reply to feedback',f})}>Reply</button>}
  </article>)
}

export function Report({orders,products,money,navigate}) {
  const active=orders.filter(o=>o.status!=='Cancelled')
  const totals=new Map()
  for (const o of active) for (const item of o.items) {
    const row=totals.get(item.sku)||{sku:item.sku,name:item.name,qty:0,value:0}
    row.qty+=item.qty
    row.value+=item.qty*item.price
    totals.set(item.sku,row)
  }
  const cards=[
    ['Order value',money(active.reduce((n,o)=>n+o.total,0)),'Invoices'],
    ['Pending orders',active.filter(o=>o.status==='Pending').length,'Orders'],
    ['Ready to ship',active.filter(o=>o.status==='Ready to ship').length,'Delivery'],
    ['Low stock',products.filter(p=>p.stock<=p.threshold).length,'Stock']
  ]
  return <>
    <div className="grid">{cards.map(([name,value,target])=>
      <button className="metric" key={name} onClick={()=>navigate(target)}>{name}<strong>{value}</strong></button>)}</div>
    <div className="row"><h2>Sales by product</h2><button onClick={()=>window.print()}>Print report</button></div>
    <p>All time · Cancelled orders excluded · Values reflect orders placed, including unfulfilled orders.</p>
    <div className="sheet">{[...totals.values()].sort((a,b)=>b.value-a.value).map(r=>
      <div className="record" key={r.sku}><div>{r.name}<small>{r.sku}</small></div><span>{r.qty} ordered</span><strong>{money(r.value)}</strong></div>)}
      {!totals.size && <p>No sales yet.</p>}</div>
  </>
}

export function OperationForm({dialog,data,money,busy,submit}) {
  const {id,person,kind,p,o,f}=dialog
  const shipping=id==='advance' && nextStage(o.status)==='Shipped'
  const role=shipping?'Staff':'Supplier'
  const choices=data.contacts.filter(c=>c.kind===role)
  const needsPerson=shipping || id==='receive'
  if (id==='invoice') return <div className="invoice">
    <h3>{data.brand.invoiceName}</h3><p>{data.brand.address} {data.brand.contact}</p>
    <p>{date(o.created)} · {o.customer||'Walk-in'}<br/>{o.address}</p>
    <Lines o={o} money={money}/><h3>Total · {money(o.total)}</h3>
    <button className="primary" onClick={()=>window.print()}>Print invoice</button>
  </div>
  function send(e) {
    e.preventDefault()
    const form=new FormData(e.currentTarget)
    const payload={action:id,...Object.fromEntries(form)}
    if (p) Object.assign(payload,{sku:p.sku,revision:p.revision})
    if (o) Object.assign(payload,{id:o.id,revision:o.revision})
    if (f) payload.id=f.id
    if (id==='contact') Object.assign(payload,{kind,id:person?.id,revision:person?.revision})
    if (id==='amend') payload.quantities=form.getAll('quantity').map(Number)
    if (id==='listing') payload.listed=form.has('listed')
    for (const k of ['discount','supplier','qty','courier']) if (form.has(k)) payload[k]=Number(form.get(k))
    submit(payload)
  }
  return <form onSubmit={send}>
    {p && <p>{p.name} · {p.sku}</p>}
    {o && <p>Order #{o.id} · {o.customer||'Walk-in'} · {money(o.total)}</p>}
    {id==='contact' && <>
      <label>Name<input name="name" required maxLength={80} defaultValue={person?.name}/></label>
      <label>Contact<input name="contact" maxLength={120} defaultValue={person?.contact}/></label>
      <label>Address<input name="address" maxLength={250} defaultValue={person?.address}/></label>
    </>}
    {needsPerson && <label>{role}<select name={shipping?'courier':'supplier'} required defaultValue={p?.supplier||''}>
      <option value="">Select {role.toLowerCase()}</option>
      {choices.map(c=><option key={c.id} value={c.id}>{c.name}</option>)}
    </select></label>}
    {needsPerson && !choices.length && <p>Add a record in {plural[role]} first.</p>}
    {shipping && <label>Tracking reference<input name="tracking" required maxLength={100}/></label>}
    {id==='receive' && <label>Quantity received<input type="number" name="qty" required min="1" max={1000000-p.stock}/></label>}
    {id==='listing' && <>
      <label>Discount (%)<input type="number" name="discount" min="0" max="100" required defaultValue={p.discount}/></label>
      <label><input type="checkbox" name="listed" defaultChecked={p.listed}/> Show in products</label>
    </>}
    {id==='amend' && o.items.map(line=><label key={line.sku}>{line.name}
      <input type="number" min="0" max="1000000" required name="quantity" defaultValue={line.qty}/></label>)}
    {id==='cancel' && <p>Restore the reserved stock and permanently cancel this order?</p>}
    {f && <p>{f.message}</p>}
    {['feedback','reply'].includes(id) && <label>Message<textarea name={f?'reply':'message'} required maxLength={500}/></label>}
    <button className="primary" disabled={busy || (needsPerson && !choices.length)}>{id==='cancel'?'Confirm cancellation':'Save'}</button>
  </form>
}
