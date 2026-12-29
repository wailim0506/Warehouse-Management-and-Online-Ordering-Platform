import {readFileSync} from 'node:fs'
import assert from 'node:assert/strict'
import {chromium} from '@playwright/test'
const origin='http://127.0.0.1:'+Number(process.env.PORT||4178)
const state=process.env.WAREHOUSE_DEMO_DIR||".warehouse"
const run=readFileSync(state+'/demo-run','utf8').trim()
const marker=await fetch(origin+'/demo-run',{redirect:'error'})
assert.ok(marker.ok && run.length===32 && await marker.text()===run,'Start a disposable npm run demo before running write tests')
const {accounts}=JSON.parse(readFileSync('../docker/demo/data.json'))
const password=readFileSync(state+'/demo-password','utf8').trim()
async function request(path,body,cookie='') {
  const response=await fetch(origin+path,{method:body?'POST':'GET',headers:{origin,cookie,'content-type':'application/json'},body:JSON.stringify(body)})
  return {status:response.status,cookie:response.headers.getSetCookie().at(-1)?.split(';')[0],data:await response.json().catch(()=>null)}
}
assert.equal((await request('/api')).status,401)
const clients=await Promise.all(accounts.map(async ({userId:uid,role})=>{
  const login=await request('/login',{uid,password})
  const call=(body)=>request(body?'/operations':'/api',body,login.cookie)
  const result=await call()
  console.log(role,login.status,result.status,result.data?.session?.modules.join(','))
  return {call,role,login,result}
}))
for (const client of clients) {
  assert.equal(client.result.status,200)
  assert.deepEqual(Object.keys(client.result.data.brand).sort(),['accent','company','currency','system'])
  assert.ok(client.result.data.session.history.length)
  assert.ok(!JSON.stringify(client.result.data).includes(password))
  if(client.result.data.session.role!=='C') assert.equal((await client.call({action:'add',sku:'X'})).status,403)
}
const store=clients.find(x=>x.role==='Storeman').call
const inward=clients.find(x=>x.role==='GoodsInward').call
const initial=(await store()).data.tables
const part=initial.Stock[0]
const reorder={action:'reorder',sku:part.partNumber,quantity:3}
assert.equal((await inward(reorder)).status,403)
assert.equal((await store(reorder)).status,200)
const pending=(await inward()).data.tables.Reorders.find(row=>!initial.Reorders.some(old=>old.reorderID===row.reorderID))
assert.ok(pending)
const receive={action:'receive',sku:part.partNumber,reorder:pending.reorderID,quantity:900}
assert.equal((await store(receive)).status,403)
assert.deepEqual((await Promise.all([inward(receive),inward(receive)])).map(r=>r.status).sort(),[200,409])
const received=(await store()).data.tables.Stock.find(p=>p.partNumber===part.partNumber)
assert.equal(Number(received.quantity),Number(part.quantity)+3)
console.log('Role checks and concurrent receipt passed')
const customer=clients.find(x=>x.role==='LmCustomer')
const other=clients.find(x=>x.role==='Customer')
const {call}=customer
const api=async()=> (await call()).data
const before=await api()
const item=before.products.find(p=>p.stock>0 && !p.favourite && !before.tables.Cart.some(r=>r.partNumber===p.sku))
assert.ok(item)
const sku=item.sku
const otherBefore=(await other.call()).data
for (const value of [true,false]) {
  assert.equal((await call({action:'favourite',sku,value})).status,200)
  assert.equal((await api()).products.find(p=>p.sku===sku).favourite,value)
  assert.deepEqual((await other.call()).data.tables,otherBefore.tables)
}
assert.equal((await call({action:'add',sku})).status,200)
assert.equal((await api()).products.find(p=>p.sku===sku).stock,item.stock-1)
assert.equal((await call({action:'remove',sku})).status,200)
assert.equal((await api()).products.find(p=>p.sku===sku).stock,item.stock)
assert.equal((await call({action:'remove',sku})).status,409)
assert.equal((await call({action:'add',sku})).status,200)
const order={action:'checkout',date:new Date(Date.now()+604800000).toISOString().slice(0,10),address:'Test destination'}
const results=await Promise.all([call(order),call(order)])
assert.deepEqual(results.map(r=>r.status).sort(),[200,409])
const after=await api()
assert.equal(after.tables.Cart.length,0)
assert.equal(after.tables.Orders.length,before.tables.Orders.length+1)
assert.deepEqual((await other.call()).data.tables.Orders,otherBefore.tables.Orders)
const own=after.tables.Orders.find(r=>!before.tables.Orders.some(x=>x.orderID===r.orderID))
const doc=(client,action,order)=>client.call({action,order})
const pendingId=otherBefore.tables.Orders.find(r=>r.status==='Pending').orderID
const bill=(await doc(other,'detail',pendingId)).data
assert.equal(bill.subtotal,339)
assert.equal(bill.total,305.1)
assert.equal((await doc(customer,'detail',pendingId)).status,404)
assert.equal((await doc(other,'invoice',pendingId)).status,404)
assert.equal((await doc(other,'confirmInvoice',pendingId)).status,409)
const paid=before.tables.Invoices.find(r=>r.status==='Paid')
assert.equal((await doc(customer,'confirmInvoice',paid.orderID)).status,409)
assert.equal((await doc(other,'invoice',paid.orderID)).status,404)
assert.equal((await doc(customer,'invoice',paid.orderID)).data.invoice,paid.invoiceNumber)
const feedback={action:'feedback',message:'Test delivery',order:own.orderID}
assert.equal((await other.call(feedback)).status,400)
assert.equal((await call(feedback)).status,200)
await (await import('./staff.mjs')).checkStaff(clients,request,own)
for(const {login,call} of clients) {
  await request('/logout',{},login.cookie)
  assert.equal((await call()).status,401)
}
console.log('Account isolation, favourites, reservations, checkout, feedback and logout passed')
if(process.env.API_ONLY) process.exit(0)
const browser=await chromium.launch()
try {
  for(const role of ['SalesManager','OrderClerk','Storeman','DepartmentManager','Delivery','GoodsInward','Customer']){
    const page=await browser.newPage({viewport:{width:1280,height:800}})
    await page.goto(origin)
    await page.fill('[name=uid]',accounts.find(a=>a.role===role).userId)
    await page.fill('[name=password]',password)
    await page.getByRole('button',{name:'Sign in'}).click()
    await page.locator('nav').waitFor({timeout:8000})
    for(const button of await page.locator('nav button').all()){
      await button.click()
      assert.equal(await page.locator('main h1').innerText(),await button.innerText())
    }
    const button=(name,root=page)=>root.getByRole('button',{name,exact:true}).first()
    const dialog=page.getByRole('dialog')
    const open=async(module,name)=>{
      await button(module).click()
      await button(name).click()
      await dialog.waitFor()
    }
    const close=()=>button('Close',dialog).click()
    const commit=async name=>{
      await button(name,dialog).click()
      await dialog.waitFor({state:'hidden'})
    }
    page.setDefaultTimeout(5000)
    if(role==='Customer'){
      await button('Orders').click()
      await button('View order').click()
      await button('Print or save PDF',dialog).waitFor()
      await close()
      await button('Invoices').click()
      {
        await button('View invoice').click()
        await commit('Confirm invoice')
        await page.getByRole('cell',{name:'confirmed',exact:true}).waitFor()
        await button('View invoice').click()
        await button('Print or save PDF',dialog).waitFor()
        assert.equal(await button('Confirm invoice',dialog).count(),0)
        const ownerCopy=async()=>{
          const res=await page.request.post(origin+'/operations',{headers:{origin},data:{action:'invoice',order:pendingId}})
          assert.equal(res.status(),200)
          return res.json()
        }
        const manager=accounts.find(a=>a.role==='SalesManager')
        const login=await request('/login',{uid:manager.userId,password})
        assert.equal(login.status,200)
        try {
          const staff=async body=>{
            const res=await request('/staff',body,login.cookie)
            assert.equal(res.status,200)
            return res.data
          }
          const read=async()=> (await request('/api',undefined,login.cookie)).data.tables
          const snapshot=async()=>{
            const invoice=await staff({action:'invoice',id:pendingId})
            const report=await staff({action:'report',period:'daily',date:otherBefore.tables.Orders.find(r=>r.orderID===pendingId).orderDate})
            const customerInvoice=await ownerCopy()
            assert.equal(invoice.discount,10)
            assert.equal(invoice.total,bill.total)
            assert.deepEqual(invoice,customerInvoice)
            assert.equal(report.find(r=>r.orderID===pendingId).orderTotal,bill.total)
            return invoice
          }
          const fixture=JSON.parse(readFileSync('../docker/demo/data.json')).tables.order_.find(o=>o.orderID===pendingId)
          const rule=(await read()).Discounts.find(d=>d.discountID===fixture.discountID)
          const original=await snapshot()
          const percentage=Number(rule.percentage)===37?38:37
          await staff({action:'discount',id:rule.discountID,percentage,range:Number(rule.discountRange),date:rule.endDate})
          assert.equal(Number((await read()).Discounts.find(d=>d.discountID===rule.discountID).percentage),percentage)
          assert.deepEqual(await snapshot(),original)
          console.log('Confirmed customer and staff invoices and daily report retained the original discount')
        } finally { await request('/logout',{},login.cookie) }
        await close()
      }
    }
    if(role==='SalesManager'){
      await open('Invoices','View invoice')
      await button('Print or save PDF',dialog).waitFor()
      await close()
      await open('Reports','Run report')
      await dialog.locator('input[type=date]').fill(new Date().toISOString().slice(0,10))
      await button('Generate',dialog).click()
      await button('Print or save PDF',dialog).waitFor()
      await close()
      await open('Discounts','Edit discount')
      await dialog.getByLabel('Percentage').fill('15')
      await commit('Save changes')
      await open('Listings','Hide listing')
      await commit('Hide listing')
      await button('Publish listing').click()
      await commit('Publish listing')
    }
    if(role==='OrderClerk'){
      await open('Orders','Confirm order')
      await commit('Confirm order')
    }
    if(role==='Storeman'){
      await open('Orders','Ready to ship')
      await commit('Ready to ship')
      await open('Stock','Edit levels')
      await dialog.getByLabel('Danger level').fill('3')
      await dialog.getByLabel('Reorder level').fill('9')
      await commit('Save changes')
      await open('Suppliers','Edit contact')
      await dialog.getByLabel('Supplier name').fill('Test warehouse supplier')
      await commit('Save changes')
    }
    if(role==='Delivery'){
      await button('Delivery').click()
      const pending=JSON.parse(readFileSync('../docker/demo/data.json')).tables.order_.find(r=>r.status==='Pending')
      await button('Complete delivery',page.getByRole('row').filter({hasText:pending.orderID})).click()
      await commit('Complete delivery')
    }
    if(role==='DepartmentManager'){
      await open('Customers','Disable account')
      await commit('Disable account')
      await button('Enable account').click()
      await commit('Enable account')
    }
    await button('Account').click()
    await page.getByRole('button',{name:'Sign out'}).click()
    await page.locator('[name=uid]').waitFor({timeout:5000})
    await page.close()
  }
  console.log('Browser navigation and sign-out passed')
} finally {await browser.close()}
