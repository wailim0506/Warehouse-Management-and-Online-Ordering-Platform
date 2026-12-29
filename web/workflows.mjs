export const stages = ['Pending','Processing','Ready to ship','Shipped','Delivered']
export const canCancel = status => stages.slice(0,3).includes(status)
export const nextStage = status => stages.slice(1)[stages.indexOf(status)]
export const salePrice = p => Math.round(p.price*(100-p.discount)/100)
export const kinds = ['Supplier','Customer','Staff']
