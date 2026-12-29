import { Desktop } from './Desktop'
import { SignIn, Account } from './Account'
import { useState } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { createRoot } from 'react-dom/client'
import { useInventory, useSave } from './inventory'
import { Catalog } from './Catalog'
import { Cart, Dialog, Editor } from './Dialogs'
import { Directory, Stock, Fulfilment, Feedback, Report, OperationForm } from './Operations'
import { salePrice } from '../workflows.mjs'
import './style.css'

const client = new QueryClient()
const menu = {
  Shop:['Products','Favourites','Orders','Feedback'],
  Warehouse:['Stock','Suppliers','Listings','Delivery'],
  Business:['Invoices','Reports','Customers','Staff']
}
const directories = {Suppliers:'Supplier',Customers:'Customer',Staff:'Staff'}

function App() {
  const {data,error:loadError} = useInventory()
  if (data?.signedOut) return <SignIn/>
  if (!data || loadError) return <main role="status">{loadError?.message || 'Loading inventory…'}</main>
  if (data.tables) return <Desktop key={data.session.uid} data={data}/>
  return <Workspace key={data.session?.uid} data={data}/>
}

function Workspace({data}) {
  const {session}=data
  const can=action=>!session || session.actions.includes(action)
  const sections=Object.fromEntries(Object.entries(menu).map(([group,pages])=>
    [group,pages.filter(name=>!session||session.modules.includes(name))]).filter(([,pages])=>pages.length))
  if (session) sections.Profile=['Account']
  const [cart,setCart] = useState(new Map())
  const [page,setPage] = useState(session?.modules[0]||'Products')
  const [dialog,setDialog] = useState(null)
  const [notice,setNotice] = useState('')
  const [version,setVersion] = useState(0)
  const save = useSave(({path,body})=>{
    setDialog(null)
    if (path==='/orders') {
      setPage('Orders')
      setCart(new Map())
      setNotice('Order placed. Stock updated.')
    } else if (path==='/products') {
      const next = new Map(cart)
      next.delete(body.sku)
      setCart(next)
      setVersion(v=>v+1)
      setNotice('Saved '+body.name+'.')
    } else setNotice(body.action==='favourite'?'':'Changes saved.')
  })
  const busy = save.isPending

  const {brand,products,contacts} = data
  const categories = [...new Set(products.map(p=>p.category))].sort()
  const format = new Intl.NumberFormat('en',{style:'currency',currency:brand.currency})
  const money = n => format.format(n/100)
  const items = [...cart.values()]
  function change(p,delta) {
    setCart(previous=>{
      const next = new Map(previous)
      const qty = (next.get(p.sku)?.qty || 0)+delta
      if (qty > p.stock) return previous
      if (qty > 0) next.set(p.sku,{...p,qty})
      else next.delete(p.sku)
      return next
    })
  }
  function open(value) {
    if (busy) return
    save.reset()
    setDialog(value && {...value,trigger:document.activeElement})
  }
  function navigate(name) {
    setPage(name)
    setNotice('')
    window.scrollTo(0,0)
  }
  const edit = product=>open({id:'editor',title:product ? 'Edit product':'New product',product})
  function submit(body,path='/operations') {
    if (!busy) save.mutate({path,body})
  }
  const favourite = p=>submit({action:'favourite',sku:p.sku,revision:p.revision,value:!p.favourite})
  const listed=products.filter(p=>p.listed && (page!=='Favourites'||p.favourite))
    .map(p=>({...p,basePrice:p.price,price:salePrice(p)}))
  const stale=items.some(item=>!listedProduct(item))
  function listedProduct(item) {
    return products.some(p=>p.listed && p.sku===item.sku && p.revision===item.revision)
  }
  function content() {
    if (page==='Account') return <Account session={session}/>
    if (directories[page]) return <Directory editable={can(directories[page])} kind={directories[page]} {...{contacts,open}}/>
    if (page==='Reports') return <Report {...data} {...{money,navigate}}/>
    if (page==='Feedback') return <Feedback reply={can('reply')} feedback={data.feedback} open={open}/>
    if (['Orders','Delivery','Invoices'].includes(page)) return <Fulfilment key={page} {...data} {...{money,open,page,can}}/>
    if (['Stock','Listings'].includes(page)) return <Stock key={page} {...data} {...{money,open}} edit={can("product") ? edit : null} listings={page==='Listings'}/>
    return <Catalog key={page+version} products={listed} {...{categories,cart,change,money,favourite}}
      edit={can('product') ? p=>edit(products.find(item=>item.sku===p.sku)) : null}/>
  }
  return <div style={{'--accent':brand.accent}}>
    <title>{brand.company} · {page}</title>
    <header><div className="bar">
      <div className="brand">
        <span id="mark">{brand.logo ? <img src="/logo.png" alt=""/> : brand.company.split(/\s+/).slice(0,2).map(s=>s[0]).join('')}</span>
        <div><strong>{brand.company}</strong><small>{brand.system}</small></div>
      </div>
      {can('order') && <button id="basket" onClick={()=>open({id:'cart',title:'Your cart'})}>
        Cart <b id="count">{items.reduce((n,p)=>n+p.qty,0)}</b>
      </button>}
    </div></header>
    <div className="workspace">
      <nav aria-label="Modules">
        {Object.entries(sections).map(([group,links])=><section key={group}>
          <small>{group}</small>
          {links.map(name=><button key={name} id={name==='Products'?'catalog':name.toLowerCase()}
            aria-pressed={page===name} onClick={()=>navigate(name)}>{name}</button>)}
        </section>)}
        <select aria-label="Module" value={page} onChange={e=>navigate(e.target.value)}>
          {Object.entries(sections).map(([group,links])=><optgroup key={group} label={group}>
            {links.map(name=><option key={name}>{name}</option>)}
          </optgroup>)}
        </select>
      </nav>
      <main>
        <div className="row">
          <h1>{page}</h1>
          {can('product') && ['Products','Stock'].includes(page) && <button className="primary" id="add" onClick={()=>edit()}>＋ New product</button>}
        </div>
        <p id="notice" role="status">{(!dialog && save.error?.message) || notice}</p>
        {content()}
      </main>
    </div>
    {dialog && <Dialog {...dialog} close={()=>open(null)} busy={busy} error={save.error?.message} accent={brand.accent}>
      {dialog.id === 'cart' ?
        <Cart signedIn={!!session} {...{items,change,money,busy,stale}} customers={contacts.filter(c=>c.kind==='Customer')}
          clear={()=>setCart(new Map())}
          place={customer=>submit({customer,lines:items.map(({sku,qty,revision})=>({sku,qty,revision}))},'/orders')}/> :
        dialog.id==='editor' ? <Editor product={dialog.product} categories={categories} currency={brand.currency} save={p=>submit(p,'/products')} busy={busy}/> :
        <OperationForm {...{dialog,data,money,busy,submit}}/>}
    </Dialog>}
  </div>
}

createRoot(document.getElementById('root')).render(<QueryClientProvider client={client}><App/></QueryClientProvider>)
