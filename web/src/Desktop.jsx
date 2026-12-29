import { StaffButtons, StaffDialog } from './Staff'
import { useState } from 'react'
import { Dialog } from './Dialogs'
import { Catalog } from './Catalog'
import { Account } from './Account'
import { useSave } from './inventory'

const label = field => field.replace(/([a-z])([A-Z])/g,'$1 $2').replace(/^./,c=>c.toUpperCase())

function Records({rows, page, send, money, busy, session, open}) {
  const request = page==='Stock' && session.canRequest
  const receive = page==='Reorders' && session.canReceive
  const [query,setQuery] = useState('')
  const filtered = rows.filter(row=>Object.values(row).join(' ').toLowerCase().includes(query.trim().toLowerCase()))
  const staff=session.role==='C'
    ? session.modules.includes('Invoices') && ['Invoices','Orders'].includes(page)
    : page!=='Reports' && (page!=='Stock'||session.actions?.includes('levels'))
  const tools=<StaffButtons {...{page,session,open,busy}}/>
  if (!rows.length) return <article>{tools}<p>No records to display.</p></article>
  const fields=Object.keys(rows[0])
  return <article className="records">
    <div className="row">
      <input type="search" placeholder={'Search '+page.toLowerCase()} aria-label="Search records"
        value={query} onChange={event=>setQuery(event.target.value)}/>
      {tools}
      <small>{filtered.length} of {rows.length}</small>
    </div>
    <div className="scroll"><table>
      <thead><tr>{fields.map(f=><th key={f}>{label(f)}</th>)}{(page==='Cart'||staff) && <th>Action</th>}{request && <th>Restock</th>}{receive && <th>Receipt</th>}</tr></thead>
      <tbody>{filtered.map((row,i)=><tr key={i}>
        {fields.map(f=><td key={f}>{row[f]==null?'—':['price','orderTotal'].includes(f)?money(row[f]*100):row[f]}</td>)}
        {staff && <td><StaffButtons {...{page,row,session,open,busy}}/></td>}
        {request && <td><form className="reorder" onSubmit={event=>{
          event.preventDefault()
          send({action:'reorder',sku:row.partNumber,quantity:Number(new FormData(event.currentTarget).get('quantity'))})
        }}><input name="quantity" aria-label="Reorder quantity" type="number" required min="1" max="99999" defaultValue="1"/>
        <button disabled={busy}>Request stock</button></form></td>}
        {receive && <td>{row.status==='processing' && <button disabled={busy}
          onClick={()=>send({action:'receive',sku:row.partNumber,reorder:row.reorderID})}>Receive</button>}</td>}
        {page==='Cart' && <td><button disabled={busy} onClick={()=>send({action:'remove',sku:row.partNumber})}>Remove</button></td>}
      </tr>)}</tbody>
    </table></div>
  </article>
}

export function Desktop({data:{session,brand,tables,products}}) {
  const [page,setPage]=useState(session.modules[0])
  const [checkout,setCheckout]=useState(false)
  const [selection,setSelection]=useState(null)
  const [notice,setNotice]=useState('')
  const pages=[...session.modules,'Account']
  const save=useSave(({body})=>{
    setSelection(null)
    setCheckout(false)
    if (body.action==='checkout') setPage('Orders')
    setNotice(({confirmInvoice:'Invoice confirmed.',reorder:'Stock requested.',receive:'Stock received.',add:'Added to cart.',remove:'Removed from cart.',checkout:'Order placed.',feedback:'Feedback sent.'})[body.action]||(body.action==='favourite'?'Favourites updated.':'Changes saved.'))
  })
  const busy=save.isPending
  function send(body){
    if (!busy) {setNotice(''); save.mutate({path:'/operations',body})}
  }
  function navigate(name){setPage(name); setNotice(''); save.reset()}
  const currency=new Intl.NumberFormat('en',{style:'currency',currency:brand.currency})
  const money=n=>currency.format(n/100)
  const cart=tables.Cart||[]
  function form(action) {
    return event=>{
      event.preventDefault()
      send({...Object.fromEntries(new FormData(event.currentTarget)),action})
    }
  }
  function content(){
    if(page==='Account') return <Account session={session}/>
    if(page==='Products'||page==='Favourites') return <Catalog key={page}
      products={page==='Products'?products:products.filter(p=>p.favourite)}
      categories={[...new Set(products.map(p=>p.category))]}
      cart={new Map()} money={money} busy={busy}
      change={p=>send({action:'add',sku:p.sku})}
      favourite={p=>send({action:'favourite',sku:p.sku,value:!p.favourite})}/>
    if(page==='Feedback'&&session.role==='C') return <article>
      <form onSubmit={form('feedback')}>
        <label>Order<select name="order"><option value="N/A">General feedback</option>
          {tables.Orders.map(o=><option key={o.orderID}>{o.orderID}</option>)}</select></label>
        <label>Message<textarea name="message" maxLength={500} required/></label>
        <button className="primary" disabled={busy}>Send feedback</button>
      </form></article>
    return <>
      {page==='Reports'&&<p>Shipped orders this year</p>}
      <Records key={page} {...{page,send,money,busy,session}} open={choice=>{save.reset();setSelection(choice)}} rows={tables[page]}/>
      {page==='Cart'&&cart.length>0&&<div className="row">
        <strong>Total {money(cart.reduce((n,r)=>n+r.quantity*r.price*100,0))}</strong>
        <button className="primary" disabled={busy} onClick={()=>{save.reset();setCheckout(true)}}>Check out</button>
      </div>}
    </>
  }
  return <div style={{'--accent':brand.accent}}>
    <title>{brand.company} · {page}</title>
    <header><div className="bar">
      <div className="brand"><span id="mark">{brand.company.slice(0,2).toUpperCase()}</span>
      <div><strong>{brand.company}</strong><small>{brand.system}</small></div></div>
      {session.role==='C' && <button disabled={busy} onClick={()=>navigate('Cart')}>Cart <b id="count">{cart.reduce((n,r)=>n+Number(r.quantity),0)}</b></button>}
    </div></header>
    <div className="workspace">
      <nav aria-label="Modules">
        <section><small>Workspace</small>{pages.map(name=><button key={name} disabled={busy}
          aria-pressed={page===name} onClick={()=>navigate(name)}>{name}</button>)}</section>
        <select aria-label="Module" disabled={busy} value={page} onChange={e=>navigate(e.target.value)}>
          {pages.map(name=><option key={name}>{name}</option>)}
        </select>
      </nav>
      <main><h1>{page}</h1>
        <p id="notice" role="status">{!selection&&!checkout&&(save.error?.message||notice)}</p>
        {content()}
      </main>
    </div>
    {selection&&<StaffDialog {...{selection,save,money,brand}} uid={session.uid} close={()=>{save.reset();setSelection(null)}}/>}
    {checkout&&<Dialog id="checkout" title="Shipping details" busy={busy} close={()=>setCheckout(false)} error={save.error?.message} accent={brand.accent}>
      <form onSubmit={form('checkout')}>
        <label>Shipping address<input name="address" required maxLength={80}/></label>
        <label>Future shipping date<input type="date" name="date" required/></label>
        <button className="primary" disabled={busy}>Place order</button>
      </form>
    </Dialog>}
  </div>
}
