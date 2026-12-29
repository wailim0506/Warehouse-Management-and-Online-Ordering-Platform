import assert from 'node:assert/strict'

export async function checkStaff(clients,request,own) {
  const user=role=>clients.find(c=>c.role===role)
  const act=role=>async(action,id,fields={},status=200)=>{
    const r=await request('/staff',{action,id,...fields},user(role).login.cookie)
    assert.equal(r.status,status,role+' '+action+' got '+r.status)
    return r.data
  }
  const manager=act('SalesManager'), clerk=act('OrderClerk'), store=act('Storeman')
  const driver=act('Delivery'), admin=act('DepartmentManager')
  const tables=async role=>(await user(role).call()).data.tables
  const order=own.orderID
  const expected={
    SalesManager:['confirm','invoice','listing','discount','assign','report','detail','levels'],
    OrderClerk:['confirm','invoice','detail'],Delivery:['detail','ship'],
    DepartmentManager:['staffStatus','customerStatus'],GoodsInward:['cancelReorder'],
    Storeman:['prepare','supplier','invoice','detail','levels','cancelReorder']
  }
  for(const client of clients) {
    assert.deepEqual([...client.result.data.session.actions].sort(),(expected[client.role]||[]).sort())
    for(const action of new Set(Object.values(expected).flat())) {
      if(!client.result.data.session.actions.includes(action)) await act(client.role)(action,order,{},403)
    }
  }
  assert.ok((await clerk('detail',order)).lines.length)
  await driver('detail',order,{},404)
  await store('prepare',order,{},409)
  await clerk('confirm',order)
  await manager('confirm',order,{},409)
  await store('prepare',order)
  await store('prepare',order,{},409)
  await driver('ship',order,{},409)
  const due=(await tables('Delivery')).Delivery.find(r=>r.orderID!==order)
  assert.ok(due)
  await driver('ship',due.orderID)
  await driver('ship',due.orderID,{},409)
  const inv=await manager('invoice',due.orderID)
  assert.ok(inv.invoice && inv.lines.length)
  await manager('invoice',order,{},404)
  const data=await tables('SalesManager')
  const feedback=data.Feedback.find(f=>f.orderID===order)
  await manager('assign',feedback.feedbackID)
  await manager('assign',feedback.feedbackID,{},409)
  const listing=data.Listings[0].itemID
  await manager('listing',listing,{enable:false})
  await manager('listing',listing,{enable:true})
  const date=new Date(Date.now()+86400000*60).toISOString().slice(0,10)
  await manager('discount',null,{percentage:10,range:5,date})
  const created=(await tables('SalesManager')).Discounts.find(d=>!data.Discounts.some(old=>old.discountID===d.discountID))
  assert.ok(created)
  await manager('discount',created.discountID,{percentage:101,range:5,date},400)
  await manager('discount',created.discountID,{percentage:12,range:5,date})
  assert.equal((await tables('SalesManager')).Discounts.find(d=>d.discountID===created.discountID).percentage,'12')
  const report=await manager('report',null,{period:'daily',date:data.Reports[0].orderDate})
  assert.ok(report.length)
  const part=data.Stock[0].partNumber
  await manager('levels',part,{danger:10,reorder:1},409)
  await store('levels',part,{danger:2,reorder:8})
  assert.equal((await tables('Storeman')).Stock.find(r=>r.partNumber===part).reorderLevel,'8')
  const previous=(await tables('Storeman')).Reorders
  assert.equal((await user('Storeman').call({action:'reorder',sku:part,quantity:4})).status,200)
  const pending=(await tables('Storeman')).Reorders.find(r=>!previous.some(old=>old.reorderID===r.reorderID))
  await store('cancelReorder',pending.reorderID)
  await store('cancelReorder',pending.reorderID,{},409)
  const supplier=(await tables('Storeman')).Suppliers[0]
  await store('supplier',supplier.supplierID,{name:'Example supplier',phone:'12345678',address:'Test address'})
  assert.equal((await tables('Storeman')).Suppliers[0].name,'Example supplier')
  await admin('staffStatus',user('DepartmentManager').result.data.session.uid,{enable:false},403)
  for(const [role,action] of [['GoodsInward','staffStatus'],['Customer','customerStatus']]){
    const target=user(role)
    await admin(action,target.result.data.session.uid,{enable:false})
    assert.equal((await target.call()).status,401)
    await admin(action,target.result.data.session.uid,{enable:true})
    assert.equal((await target.call()).status,401)
  }
  console.log('Staff handoff, permissions, documents, administration and revocation passed')
}
