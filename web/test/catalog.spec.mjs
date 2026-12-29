import { test, expect } from '@playwright/test'
import { cpSync, mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { once } from 'node:events'
import { warehouse } from '../server.mjs'

async function preview(page, source) {
  const root = mkdtempSync(join(tmpdir(),'warehouse-ui-'))
  let server
  try {
    for (const file of ['brand.json','sample.json','products']) {
      const path = new URL('../../'+source+'/'+file, import.meta.url)
      if (file === 'products' && source !== 'catalog') continue
      cpSync(path,join(root,file),{recursive:true})
    }
    server = warehouse(root,'preview').listen(0,'127.0.0.1')
    await once(server,'listening')
    await page.goto('http://127.0.0.1:'+server.address().port)
    await expect(page.locator('article').first()).toBeVisible()
  } catch (e) {
    cleanup()
    throw e
  }
  function cleanup() {
    server?.close()
    rmSync(root,{recursive:true,force:true})
  }
  return cleanup
}

test('parts catalog loads external images and filters by SKU', async ({page})=>{
  const cleanup = await preview(page,'catalog')
  try {
    await expect(page.locator('.photo img')).toHaveCount(20)
    await page.locator('.photo img').evaluateAll(images=>Promise.all(images.map(i=>i.decode())))
    await page.fill('#search','A00001')
    await expect(page.locator('article')).toHaveCount(1)
    await expect(page.locator('article')).toContainText('Tinned Plate')
  } finally { cleanup() }
})

test('mobile stationery store saves a product and fulfills an order', async ({page})=>{
  await page.setViewportSize({width:390,height:844})
  const cleanup = await preview(page,'examples/stationery')
  try {
    await page.click('#add')
    await expect(page.getByRole('dialog')).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(page.locator('#add')).toBeFocused()
    await page.click('#add')
    const item = {name:'Blue journal',sku:'BOOK-12',unit:'book',category:'Paper',stock:'6',threshold:'2',price:'4.75'}
    for (const [key,value] of Object.entries(item)) await page.fill('[name="'+key+'"]',value)
    await page.click('#form button')
    await page.getByRole('button',{name:'Edit Blue journal'}).click()
    await page.fill('[name=price]','5.25')
    await page.click('#form button')
    await expect(page.getByText('$5.25')).toBeVisible()
    await page.fill('#search',item.sku)
    await page.click('.tint')
    await page.click('#basket')
    await page.getByRole('button',{name:'+',exact:true}).click()
    await expect(page.locator('#total')).toHaveText('$10.50')
    await page.click('#place')
    await page.click('summary')
    await expect(page.locator('details')).toContainText(item.name)
    await page.reload()
    await page.fill('#search',item.sku)
    await expect(page.locator('article')).toContainText('4 × book')
    expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true)
  } finally { cleanup() }
})

test('supplier to delivery, invoice, response and sales summary', async ({page})=>{
  const cleanup=await preview(page,'examples/stationery')
  const module=name=>page.locator('nav').getByRole('button',{name,exact:true}).click()
  const click=name=>page.getByRole('button',{name,exact:true}).click()
  const dialog=page.getByRole('dialog')
  const save=async()=>{
    await dialog.getByRole('button',{name:'Save',exact:true}).click()
    await expect(dialog).toBeHidden()
  }
  try {
    for (const [name,kind,record] of [['Suppliers','supplier','Paper Mill'],['Customers','customer','Sample Store'],['Staff','staff','Courier A']]) {
      await module(name)
      await click('＋ New '+kind)
      await page.fill('[name=name]',record)
      await page.fill('[name=address]','Example Road')
      await save()
      await expect(page.locator('article')).toContainText(record)
    }
    await module('Stock')
    await page.locator('.record').filter({hasText:'PEN-01'}).getByRole('button',{name:'Receive'}).click()
    await page.selectOption('[name=supplier]',{label:'Paper Mill'})
    await page.fill('[name=qty]','8')
    await save()
    await expect(page.locator('.record').filter({hasText:'PEN-01'})).toContainText('20 × box')
    await module('Listings')
    await page.locator('.record').filter({hasText:'PEN-01'}).getByRole('button').click()
    await page.fill('[name=discount]','20')
    await save()
    await module('Products')
    await click('Favourite Graphite pencil set')
    await expect(page.locator('.star[aria-pressed=true]')).toHaveCount(1)
    await module('Favourites')
    await page.click('.tint')
    await page.click('#basket')
    await dialog.locator('select').selectOption({index:1})
    await expect(page.locator('#total')).toHaveText('$6.80')
    await page.click('#place')
    await page.click('summary')
    await click('Edit quantities')
    await page.fill('[name=quantity]','2')
    await save()
    await expect(page.locator('summary')).toContainText('$13.60')
    await click('Give feedback')
    await page.fill('[name=message]','Please pack separately')
    await save()
    for (const status of ['Processing','Ready to ship']) {
      await click('Mark as '+status)
      await save()
    }
    await module('Delivery')
    await page.click('summary')
    await click('Mark as Shipped')
    await page.selectOption('[name=courier]',{label:'Courier A'})
    await page.fill('[name=tracking]','LOCAL-123')
    await save()
    await click('Mark as Delivered')
    await save()
    await expect(page.locator('details')).toContainText('LOCAL-123')
    await module('Invoices')
    await page.click('summary')
    await click('View invoice')
    await expect(dialog).toContainText('Example Road')
    await expect(dialog).toContainText('$13.60')
    await page.keyboard.press('Escape')
    await module('Feedback')
    await click('Reply')
    await page.fill('[name=reply]','Packed as requested')
    await save()
    await module('Reports')
    await expect(page.locator('.record')).toContainText('$13.60')
    await page.reload()
    await page.setViewportSize({width:390,height:844})
    for(const name of ['Stock','Delivery','Invoices','Reports','Feedback','Staff']) {
      await page.getByLabel('Module',{exact:true}).selectOption({label:name})
      await expect(page.locator('h1')).toHaveText(name)
      expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true)
    }
  } finally {cleanup()}
})
