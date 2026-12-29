import { useState } from 'react'
import * as Modal from '@radix-ui/react-dialog'

export function Dialog({title,close,children,busy,error,id,trigger,accent}) {
  return <Modal.Root open onOpenChange={open=>{if (!open && !busy) close()}}>
    <Modal.Portal>
      <Modal.Overlay className="backdrop"/>
      <Modal.Content id={id} className="dialog" style={{'--accent':accent}}
        aria-describedby={undefined} onCloseAutoFocus={event=>{
          event.preventDefault()
          if (trigger?.isConnected) trigger.focus()
          else document.getElementById('orders')?.focus()
        }}>
        <div className="row">
          <Modal.Title>{title}</Modal.Title>
          <Modal.Close className="close" aria-label="Close" disabled={busy}>×</Modal.Close>
        </div>
        {error && <p role="alert">{error}</p>}
        {children}
      </Modal.Content>
    </Modal.Portal>
  </Modal.Root>
}

export function Editor({product, categories, currency, save, busy}) {
  function submit(event) {
    event.preventDefault()
    const item = Object.fromEntries(new FormData(event.currentTarget))
    item.stock = Number(item.stock)
    item.threshold = Number(item.threshold)
    item.price = Math.round(Number(item.price)*100)
    if (product) item.revision = product.revision
    save(item)
  }
  return <form id="form" onSubmit={submit}>
    <label>Product name<input name="name" required maxLength={80} defaultValue={product?.name}/></label>
    <div className="pair">
      <label>SKU<input name="sku" required maxLength={64} readOnly={!!product} defaultValue={product?.sku}/></label>
      <label>Category<input name="category" required maxLength={80} list="categories" defaultValue={product?.category}/></label>
      <label>Price {currency}<input name="price" type="number" min="0" max="1000000" step=".01" required
        defaultValue={product && (product.price/100).toFixed(2)}/></label>
      <label>Unit<input name="unit" required maxLength={80} placeholder="box, kg, piece" defaultValue={product?.unit}/></label>
      <label>Units on hand<input name="stock" type="number" min="0" max="1000000" required defaultValue={product?.stock}/></label>
      <label>Low stock at<input name="threshold" type="number" min="0" max="1000000" required defaultValue={product?.threshold}/></label>
    </div>
    <datalist id="categories">{categories.map(c=><option key={c} value={c}/>)}</datalist>
    <p>For a photo, place a PNG named after the SKU in the catalog’s products folder and refresh.</p>
    <button className="primary" disabled={busy}>Save product</button>
  </form>
}

export function Cart({items, change, money, place, busy, customers, signedIn, stale, clear}) {
  const [customer,setCustomer]=useState('')
  return <>
    {!items.length && <p>Your cart is empty.</p>}
    {items.map(p=><div key={p.sku}>
      <h3>{p.name}</h3>
      <div className="row">
        <button disabled={busy} onClick={()=>change(p,-1)}>−</button>
        <span>{p.qty} × {p.unit}</span>
        <button disabled={busy || p.qty >= p.stock} onClick={()=>change(p,1)}>+</button>
        <strong>{money(p.qty*p.price)}</strong>
      </div>
    </div>)}
    {!signedIn && <label>Customer<select value={customer} onChange={e=>setCustomer(e.target.value)}>
      <option value="">Walk-in</option>
      {customers.map(c=><option key={c.id} value={c.id}>{c.name} · {c.address}</option>)}
    </select></label>}
    {stale && <p>Products changed. <button onClick={clear}>Clear cart</button> and reselect items.</p>}
    <h3 className="row">Total <span id="total">{money(items.reduce((sum,p)=>sum+p.qty*p.price,0))}</span></h3>
    <button className="primary" id="place" disabled={busy || stale || !items.length} onClick={()=>place(Number(customer))}>Place order</button>
  </>
}
