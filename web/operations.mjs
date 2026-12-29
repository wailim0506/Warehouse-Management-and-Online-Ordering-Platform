import { canCancel, nextStage, kinds } from './workflows.mjs'

export class InputError extends Error {}
export function check(ok, message) {
  if (!ok) throw new InputError(message)
}

function text(value, limit=160, optional=false) {
  check(typeof value === 'string' && (optional || value.trim()) && value.length<=limit, 'Check the required fields and lengths.')
  return value.trim()
}

export function migrate(db) {
  const version = db.prepare('PRAGMA user_version').get().user_version
  check(version <= 2, 'Database requires a newer server.')
  if (version === 2) return
  if (version === 0) db.exec(`CREATE TABLE contacts(id INTEGER PRIMARY KEY, kind TEXT, name TEXT, contact TEXT, address TEXT, revision INTEGER DEFAULT 1);
    ALTER TABLE products ADD COLUMN discount INTEGER DEFAULT 0;
    ALTER TABLE products ADD COLUMN listed INTEGER DEFAULT 1;
    ALTER TABLE products ADD COLUMN favourite INTEGER DEFAULT 0;
    ALTER TABLE products ADD COLUMN supplier INTEGER REFERENCES contacts(id);
    ALTER TABLE orders ADD COLUMN status TEXT DEFAULT 'Pending';
    ALTER TABLE orders ADD COLUMN revision INTEGER DEFAULT 1;
    ALTER TABLE orders ADD COLUMN customer TEXT DEFAULT '';
    ALTER TABLE orders ADD COLUMN address TEXT DEFAULT '';
    ALTER TABLE orders ADD COLUMN tracking TEXT DEFAULT '';
    ALTER TABLE orders ADD COLUMN courier TEXT DEFAULT '';
    CREATE TABLE events(id INTEGER PRIMARY KEY, created TEXT, orderId INTEGER REFERENCES orders(id), status TEXT, note TEXT);
    CREATE TABLE feedback(id INTEGER PRIMARY KEY, created TEXT, orderId INTEGER REFERENCES orders(id), message TEXT, reply TEXT DEFAULT '');
    CREATE TABLE receipts(id INTEGER PRIMARY KEY, created TEXT, sku TEXT, supplier TEXT, qty INTEGER);
    PRAGMA user_version=1`)
  db.exec(`ALTER TABLE orders ADD COLUMN owner TEXT;
    CREATE TABLE favourites(account TEXT,sku TEXT COLLATE NOCASE REFERENCES products(sku),PRIMARY KEY(account,sku));
    PRAGMA user_version=2`)
}

export function operations(db) {
  function contact(id,kind) {
    const person = Number.isSafeInteger(id) && db.prepare('SELECT * FROM contacts WHERE id=? AND kind=?').get(id,kind)
    check(person,'Select a valid '+kind.toLowerCase()+'.')
    return person
  }
  function event(id,status,note='') {
    db.prepare('INSERT INTO events(created,orderId,status,note) VALUES(?,?,?,?)')
      .run(new Date().toISOString(),id,status,note)
  }
  function update(a,user) {
    check(a && typeof a.action==='string','Choose an action.')
    const {action,id,revision}=a
    if (action==='contact') {
      check(kinds.includes(a.kind),'Choose a contact type.')
      const fields=[text(a.name,80),text(a.contact,120,true),text(a.address,250,true)]
      if (id===undefined) db.prepare('INSERT INTO contacts(name,contact,address,kind) VALUES(?,?,?,?)').run(...fields,a.kind)
      else {
        contact(id,a.kind)
        check(Number.isSafeInteger(revision) && db.prepare('UPDATE contacts SET name=?,contact=?,address=?,revision=revision+1 WHERE id=? AND revision=?')
          .run(...fields,id,revision).changes,'Contact changed. Refresh and retry.')
      }
      return
    }
    if (action==='reply') {
      check(Number.isSafeInteger(id) && db.prepare("UPDATE feedback SET reply=? WHERE id=? AND reply=''").run(text(a.reply,500),id).changes,'Feedback already handled or unavailable.')
      return
    }
    if (['listing','receive','favourite'].includes(action)) {
      const p=typeof a.sku==='string' && db.prepare('SELECT * FROM products WHERE sku=?').get(a.sku)
      check(p && p.revision===revision,'Product changed. Refresh and retry.')
      if (action==='favourite') {
        check(typeof a.value==='boolean','Choose a favourite state.')
        if (user?.role==='C') {
          check(p.listed,'Unavailable product.')
          if (a.value) db.prepare('INSERT OR IGNORE INTO favourites VALUES(?,?)').run(user.account,p.sku)
          else db.prepare('DELETE FROM favourites WHERE account=? AND sku=?').run(user.account,p.sku)
          return
        }
        db.prepare('UPDATE products SET favourite=? WHERE sku=?').run(Number(a.value),p.sku)
      } else if (action==='listing') {
        check(Number.isInteger(a.discount) && a.discount>=0 && a.discount<=100 && typeof a.listed==='boolean','Use a percentage from 0 to 100.')
        db.prepare('UPDATE products SET discount=?,listed=?,revision=revision+1 WHERE sku=?').run(a.discount,Number(a.listed),p.sku)
      } else {
        const vendor=contact(a.supplier,'Supplier')
        check(Number.isInteger(a.qty) && a.qty>0 && a.qty+p.stock<=1000000,'Check the receipt quantity.')
        db.prepare('UPDATE products SET stock=stock+?,supplier=?,revision=revision+1 WHERE sku=?').run(a.qty,vendor.id,p.sku)
        db.prepare('INSERT INTO receipts(created,sku,supplier,qty) VALUES(?,?,?,?)').run(new Date().toISOString(),p.sku,vendor.name,a.qty)
      }
      return
    }
    const o=Number.isSafeInteger(id) && db.prepare('SELECT * FROM orders WHERE id=?').get(id)
    check(o && (user?.role!=='C' || o.owner===user.account) && o.revision===revision,'Order changed. Refresh and retry.')
    if (user?.role==='MP04') check(['Ready to ship','Shipped'].includes(o.status),'Order is not ready for delivery.')
    if (['MP02','MP06'].includes(user?.role) && action==='advance') check(['Pending','Processing'].includes(o.status),'Delivery team required.')
    if (action==='feedback') {
      db.prepare('INSERT INTO feedback(created,orderId,message) VALUES(?,?,?)').run(new Date().toISOString(),id,text(a.message,500))
      return
    }
    const items=JSON.parse(o.items)
    if (action==='cancel') {
      check(canCancel(o.status),'Cannot cancel after shipping.')
      for (const item of items) {
        check(db.prepare('UPDATE products SET stock=stock+?,revision=revision+1 WHERE sku=? AND stock+?<=1000000')
          .run(item.qty,item.sku,item.qty).changes,'Cannot restore inventory. Check the stock limit.')
      }
      db.prepare("UPDATE orders SET status='Cancelled',revision=revision+1 WHERE id=?").run(id)
      event(id,'Cancelled','Inventory restored')
      return
    }
    if (action==='amend') {
      check(o.status==='Pending' && Array.isArray(a.quantities) && a.quantities.length===items.length,'Only pending orders can be edited.')
      let total=0
      items.forEach((item,i)=>{
        const qty=a.quantities[i]
        check(Number.isInteger(qty) && qty>=0 && qty<=1000000,'Invalid quantity.')
        const delta=item.qty-qty
        if (delta) check(db.prepare('UPDATE products SET stock=stock+?,revision=revision+1 WHERE sku=? AND stock+? BETWEEN 0 AND 1000000')
          .run(delta,item.sku,delta).changes,'Insufficient stock or storage limit reached.')
        item.qty=qty
        total+=qty*item.price
      })
      const remaining=items.filter(item=>item.qty)
      check(remaining.length && Number.isSafeInteger(total),'Keep at least one item or cancel the order.')
      db.prepare('UPDATE orders SET items=?,total=?,revision=revision+1 WHERE id=?').run(JSON.stringify(remaining),total,id)
      event(id,'Updated','Quantities changed')
      return
    }
    const status=nextStage(o.status)
    check(action==='advance' && status,'Order cannot advance.')
    const tracking=status==='Shipped' ? text(a.tracking,100) : o.tracking
    const courier=status==='Shipped' ? contact(a.courier,'Staff').name : o.courier
    db.prepare('UPDATE orders SET status=?,courier=?,tracking=?,revision=revision+1 WHERE id=?').run(status,courier,tracking,id)
    event(id,status,status==='Shipped' ? courier+' · '+tracking : '')
  }
  return {contact,event,update,snapshot:()=>({
    contacts:db.prepare('SELECT * FROM contacts ORDER BY name').all(),
    receipts:db.prepare('SELECT * FROM receipts ORDER BY id DESC').all(),
    feedback:db.prepare('SELECT * FROM feedback ORDER BY id DESC').all(),
    events:db.prepare('SELECT * FROM events ORDER BY id').all()
  })}
}
