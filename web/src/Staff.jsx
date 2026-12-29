import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Dialog } from './Dialogs'

export function StaffButtons({page,row,session,open,busy}) {
  function button(action,title,id,enable) {
    const customer=session.role==='C'
    if (customer ? !['detail','invoice'].includes(action) : !session.actions?.includes(action)) return null
    return <button disabled={busy} onClick={event=>open({action,title,id,row,enable,customer,trigger:event.currentTarget})}>{title}</button>
  }
  if (!row) {
    if (page==='Discounts') return button('discount','New discount')
    if (page==='Reports') return button('report','Run report')
    return null
  }
  switch (page) {
    case 'Orders':
    case 'Delivery':
    case 'Shipped':
      return <div className="staff-actions">
        {button('detail','View order',row.orderID)}
        {row.status==='Pending' && button('confirm','Confirm order',row.orderID)}
        {row.status==='Processing' && button('prepare','Ready to ship',row.orderID)}
        {row.status==='Ready to Ship' && button('ship','Complete delivery',row.orderID)}
      </div>
    case 'Invoices': return button('invoice','View invoice',row.orderID)
    case 'Stock': return button('levels','Edit levels',row.partNumber)
    case 'Reorders': return row.status==='processing' && button('cancelReorder','Cancel request',row.reorderID)
    case 'Listings': return button('listing',row.status==='Enable'?'Hide listing':'Publish listing',row.itemID,row.status!=='Enable')
    case 'Discounts': return button('discount','Edit discount',row.discountID)
    case 'Suppliers': return button('supplier','Edit contact',row.supplierID)
    case 'Feedback': return row.staffID ? 'Assigned' : button('assign','Assign to me',row.feedbackID)
    case 'Staff':
    case 'Customers': {
      const id=row.staffID||row.customerID
      if (id===session.uid) return 'Your account'
      return button(row.staffID?'staffStatus':'customerStatus',row.status==='active'?'Disable account':'Enable account',id,row.status!=='active')
    }
  }
}

const warnings={
  cancelReorder:'Cancel this outstanding stock request?',
  prepare:'Deduct the ordered quantities from inventory and release this order for delivery?',
  confirm:'Move this pending order into processing?',
  ship:'Confirm that the customer received this delivery. Early completion is blocked.',
  assign:'Take responsibility for this feedback?'
}

async function readDocument(body,signal,customer) {
  const response=await fetch(customer?'/operations':'/staff',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body),signal})
  if (response.status===401) window.location.reload()
  if (!response.ok) throw Error('Record unavailable. Check access and refresh.')
  return response.json()
}

export function StaffDialog({selection,close,save,money,brand,uid}) {
  const {action,title,id,row,enable,trigger,customer}=selection
  const [range,setRange]=useState(null)
  const report=action==='report'
  const document=action==='invoice'||action==='detail'
  const query=useQuery({
    queryKey:['staff',uid,action,id,range],
    enabled:document||!!range,
    queryFn:({signal})=>readDocument(customer?{action,order:id}:{action,id,...range},signal,customer),
    gcTime:0,retry:false
  })
  function submit(event) {
    event.preventDefault()
    const fields=Object.fromEntries(new FormData(event.currentTarget))
    if (report) {setRange(fields);return}
    if (action==='levels') {
      fields.danger=Number(fields.danger)
      fields.reorder=Number(fields.reorder)
    }
    if (action==='discount') {
      fields.percentage=Number(fields.percentage)
      fields.range=Number(fields.range)
    }
    save.mutate({path:'/staff',body:{action,id,enable,...fields}})
  }
  const rows=report?query.data:query.data?.lines
  return <Dialog id="staff-action" title={title} trigger={trigger} accent={brand.accent}
    close={close} busy={save.isPending} error={save.error?.message||query.error?.message}>
    {id && <p>{id} · {row.name||row.status||row.jobTitle||row.type||title}</p>}
    {!document && <form onSubmit={submit}>
      {report && <>
        <label>Period<select name="period"><option value="daily">Day</option><option value="monthly">Month</option><option value="yearly">Year</option></select></label>
        <label>Date within period<input name="date" type="date" required/></label>
      </>}
      {action==='levels' && <>
        <label>Danger level<input name="danger" type="number" required min="1" max="99999" defaultValue={row.dangerLevel}/></label>
        <label>Reorder level<input name="reorder" type="number" required min="1" max="99999" defaultValue={row.reorderLevel}/></label>
        <small>Reorder level must be at least the danger level.</small>
      </>}
      {action==='supplier' && <>
        <label>Supplier name<input name="name" defaultValue={row.name} required maxLength={50}/></label>
        <label>Phone<input name="phone" defaultValue={row.phone} required maxLength={20}/></label>
        <label>Address<input name="address" defaultValue={row.address} required maxLength={70}/></label>
      </>}
      {action==='discount' && <>
        <label>Percentage<input type="number" name="percentage" min="1" max="100" defaultValue={row?.percentage} required/></label>
        <label>Discount range<input type="number" name="range" min="1" max="999" defaultValue={row?.discountRange} required/></label>
        <label>End date<input name="date" type="date" min={row?.postDate} defaultValue={row?.endDate} required/></label>
      </>}
      {warnings[action] && <p>{warnings[action]}</p>}
      {action.endsWith('Status') && <p>{enable?'Restore sign-in access?':'Block sign-in and revoke access on the next request?'}</p>}
      {action==='listing' && <p>{enable?'Make this product available to customers?':'Remove this product from the customer catalog?'}</p>}
      <button className="primary" disabled={save.isPending||query.isFetching}>{report?'Generate':['supplier','discount','levels'].includes(action)?'Save changes':title}</button>
    </form>}
    {query.isFetching && <p role="status">Loading records…</p>}
    {rows && <section className="invoice staff-document">
      <h3>{brand.company}</h3>
      <p>{report?('Shipped orders · '+range.period+' · '+range.date):query.data.invoice?'Invoice '+query.data.invoice+' · Order '+id:'Order '+id}</p>
      {query.data.address && <p>Deliver to {query.data.address}</p>}
      {!rows.length && <p>No records for this period.</p>}
      {rows.map((line,i)=><div key={i} className="row">
        <span>{report?line.orderID+' · '+line.orderDate:line.sku+' · '+line.quantity+' × '+money(line.price*100)}</span>
        <strong>{money(100*(report?line.orderTotal:line.price*line.quantity))}</strong>
      </div>)}
      {query.data.discount>0 && <>
        <div className="row"><span>Subtotal</span><strong>{money(query.data.subtotal*100)}</strong></div>
        <div className="row"><span>Discount ({query.data.discount}%)</span><strong>−{money((query.data.subtotal-query.data.total)*100)}</strong></div>
      </>}
      <div className="row"><strong>Total</strong><strong>{money(100*(query.data.total??rows.reduce((total,r)=>total+Number(report?r.orderTotal:r.price*r.quantity),0)))}</strong></div>
      {customer && action==='invoice' && row.status===null &&
        <button className="primary" disabled={save.isPending}
          onClick={()=>save.mutate({path:'/operations',body:{action:'confirmInvoice',order:id}})}>Confirm invoice</button>}
      <button onClick={()=>window.print()}>Print or save PDF</button>
    </section>}
  </Dialog>
}
