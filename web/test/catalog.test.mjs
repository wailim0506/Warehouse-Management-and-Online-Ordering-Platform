import test from 'node:test'
import assert from 'node:assert/strict'
import {mkdtempSync, copyFileSync, rmSync, writeFileSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {once} from 'node:events'
import {openStore,validSku} from '../store.mjs'
import {warehouse} from '../server.mjs'

function fixture(t) {
  const root = mkdtempSync(join(tmpdir(),'store-'))
  t.after(()=>rmSync(root,{recursive:true,force:true}))
  for (const file of ['brand.json','sample.json']) {
    copyFileSync(new URL('../../examples/stationery/'+file,import.meta.url),join(root,file))
  }
  return root
}

test('stores are independent and only seeded once', t=>{
  const root = fixture(t)
  const store = openStore(root)
  const p = store.snapshot().products[0]
  store.save({...p,stock:18})
  assert.throws(()=>store.save(p),/changed/)
  store.close()
  writeFileSync(join(root,'sample.json'),'[]')
  const reopened = openStore(root)
  const other = openStore(fixture(t))
  t.after(()=>{reopened.close();other.close()})
  assert.equal(reopened.snapshot().products[0].stock,18)
  assert.deepEqual(other.snapshot().products[0],p)
})

test('invalid orders roll back every line and completed orders preserve price', t=>{
  const store = openStore(fixture(t))
  t.after(()=>store.close())
  const before = store.snapshot()
  const [p,q] = before.products
  const line = {...p,qty:1,price:0}
  assert.throws(()=>store.order([line,{...q,qty:q.stock+1}]),/changed/)
  assert.deepEqual(store.snapshot(),before)
  store.order([line])
  assert.throws(()=>store.order([line]),/changed/)
  const saved = store.snapshot().products[0]
  assert.equal(saved.stock,p.stock-1)
  store.save({...saved,price:42})
  assert.equal(store.snapshot().orders[0].total,p.price)
})

test('arbitrary product categories, whole stock and safe filenames', t=>{
  const store = openStore(fixture(t))
  t.after(()=>store.close())
  for (const bad of ['../item','CON','x.png','a/b','placeholder']) assert.equal(validSku(bad),false)
  const item = {sku:'TEA-1',name:'Green tea',category:'Food',unit:'bag',price:900,stock:3,threshold:1}
  store.save(item)
  assert.throws(()=>store.save({...item,sku:'tea-1'}),/already exists/)
  assert.throws(()=>store.save({...item,sku:'TEA-2',stock:-1}),/Stock/)
  assert.equal(store.snapshot().products.find(p=>p.sku===item.sku).unit,'bag')
})

test('local API rejects cross-origin writes and does not serve database files', async t=>{
  const server = warehouse(fixture(t),'preview').listen(0,'127.0.0.1')
  await once(server,'listening')
  t.after(()=>server.close())
  const url = 'http://127.0.0.1:'+server.address().port
  for (const path of ['/.warehouse/inventory.sqlite','/brand.json','/products/%2F.png']) {
    assert.equal((await fetch(url+path)).status,404)
  }
  const post = origin=>fetch(url+'/orders',{method:'POST',headers:{origin,'Content-Type':'application/json'},
    body:JSON.stringify([{sku:'PEN-01',revision:1,qty:2}])})
  assert.equal((await post('https://example.org')).status,403)
  assert.equal((await post(url)).status,200)
  assert.equal((await (await fetch(url+'/api')).json()).orders.length,1)
})

test('amendments are atomic, prices are frozen and cancellation restores stock once', t=>{
  const db=openStore(fixture(t))
  t.after(()=>db.close())
  const p=db.snapshot().products.find(p=>p.sku==='PEN-01')
  db.update({action:'listing',sku:p.sku,revision:1,discount:20,listed:true})
  db.order([{sku:p.sku,revision:2,qty:2}])
  const amend={action:'amend',id:1,revision:1,quantities:[20]}
  assert.throws(()=>db.update(amend),/Insufficient/)
  db.update({...amend,quantities:[3]})
  const state=db.snapshot()
  assert.equal(state.orders[0].total,2040)
  assert.equal(state.products.find(row=>row.sku===p.sku).stock,9)
  assert.throws(()=>db.update(amend),/changed/)
  db.update({action:'cancel',id:1,revision:2})
  assert.throws(()=>db.update({action:'cancel',id:1,revision:3}),/Cannot cancel/)
  assert.equal(db.snapshot().products.find(row=>row.sku===p.sku).stock,p.stock)
})

test('hidden listings cannot be ordered and invalid receipts leave no history', t=>{
  const db=openStore(fixture(t))
  t.after(()=>db.close())
  const p=db.snapshot().products[0]
  db.update({action:'listing',sku:p.sku,revision:1,discount:10,listed:false})
  assert.throws(()=>db.order([{sku:p.sku,revision:2,qty:1}]),/changed/)
  assert.throws(()=>db.update({action:'receive',sku:p.sku,revision:2,supplier:9,qty:1}),/supplier/)
  assert.equal(db.snapshot().receipts.length,0)
})

test('legacy inventory upgrade keeps orders and prices without re-seeding', async t=>{
  const {DatabaseSync} = await import('node:sqlite')
  const {mkdirSync} = await import('node:fs')
  const root=fixture(t)
  const dir=join(root,'.warehouse')
  mkdirSync(dir)
  const old=new DatabaseSync(join(dir,'inventory.sqlite'))
  old.exec(`CREATE TABLE settings(currency TEXT);
    INSERT INTO settings VALUES('USD');
    CREATE TABLE products(sku TEXT PRIMARY KEY,name TEXT,category TEXT,unit TEXT,stock INTEGER,threshold INTEGER,price INTEGER,revision INTEGER);
    INSERT INTO products VALUES('BOX','Boxes','Storage','box',7,4,100,9);
    CREATE TABLE orders(id INTEGER PRIMARY KEY,created TEXT,total INTEGER,items TEXT);
    INSERT INTO orders VALUES(15,'2026-01-01',100,'[{"sku":"BOX","qty":1,"price":100}]');`)
  old.close()
  const db=openStore(root)
  t.after(()=>db.close())
  const {products,orders}=db.snapshot()
  assert.equal(products.length,1)
  assert.equal(products[0].price,100)
  assert.equal(products[0].revision,9)
  assert.equal(products[0].listed,1)
  assert.equal(orders[0].id,15)
  assert.equal(orders[0].status,'Pending')
  assert.equal(orders[0].items[0].sku,'BOX')
})
