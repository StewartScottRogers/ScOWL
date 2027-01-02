# AdventureWorks

Microsoft's sample bicycle maker, in the edition of 2022: who buys, what is made and bought, and who works there. The ontology covers 60 of its 71 tables. The words start with `aw:`, which is `http://example.com/adventureworks/`.

| File in `ontology/` | What it covers |
|---|---|
| `meaning.ttl`, `sales.ttl` | Parties, customers and sales orders |
| `trade.ttl` | Order lines, sales reasons, carriers, exchange rates and tax |
| `products.ttl` | Products, offers, stock, work orders and transactions |
| `purchasing.ttl` | Vendors and purchase orders |
| `people.ttl` | Employees, addresses, contacts, territories and cards |

The main things:

| Class | What it is | Main properties |
|---|---|---|
| `aw:Party` | A person or an organisation. `aw:Person`, `aw:Store` and `aw:Vendor` are kinds of it | `aw:name`, `aw:address` |
| `aw:Employee` | A person who works there. `aw:SalesPerson` is a kind of it | `aw:jobTitle`, `aw:hireDate` |
| `aw:Customer` | Someone who buys | `aw:buyer`: a party |
| `aw:Order` | A sale | `aw:placedBy`, `aw:orderDate`, `aw:total`, `aw:salesPerson`, `aw:inTerritory` |
| `aw:OrderLine` | A product on a sale | `aw:partOf`, `aw:about`: a product. `aw:quantity`, `aw:lineTotal` |
| `aw:Product` | A bicycle or a part | `aw:thingName`, `aw:inSubcategory`, `aw:listPrice` |
| `aw:PurchaseOrder` | What the company buys | `aw:orderedFrom`: a vendor. `aw:purchaseTotal` |
| `aw:WorkOrder` | What the factory makes | `aw:about`, `aw:quantity`, `aw:scrapped` |
| `aw:Assignment` | An employee in a department for a time | `aw:employee`, `aw:department`, `aw:startDate`, `aw:endDate` |
| `aw:PhoneEntry` | One phone number with its type | `aw:phoneOf`, `aw:phoneNumber`, `aw:phoneType` |
| `aw:AddressUse` | An address used for one purpose | `aw:addressOf`, `aw:usedAddress`, `aw:addressType` |

[Every class and property](words.md) is listed on its own page.

## What surprises people

- **Parties have `aw:name`, everything else has `aw:thingName`.** A person's `aw:name` is only the last name, and many people share one.
- **Order amounts are in US dollars,** also for orders with another currency. **Bill-of-materials lines with an `aw:endDate` are no longer used.**
- **A customer can have two buyers.** 635 customers are a person who buys for a store. Add `?buyer a aw:Store` for one.
- **A customer is not a person.** It is the role of buying.
- **`aw:Order` is only sales.** Purchases are `aw:PurchaseOrder`.
- **`aw:about` leads to a product** from many kinds of record, and several share `aw:quantity` and `aw:listPrice`. Say the class, such as `a aw:OrderLine`.
- **The department now** is the assignment without an `aw:endDate`.
- **`aw:phone` and `aw:address` do not say which kind.** For a mobile or home one, go through `aw:PhoneEntry` or `aw:AddressUse`.
- **A step of a work order** has its plan at `aw:scheduledStartDate` and what happened at `aw:actualStartDate`. A work order has `aw:startDate`. The product of a step is `aw:stepOf`, then `aw:about`.
- **Every sales order is shipped:** `aw:orderStatus` is always 5.
- `aw:productLine`, `aw:productClass`, `aw:style` and `aw:stateCode` are padded with spaces, like `aw:language`.
- `aw:total` includes tax and freight.
- A translation's words are at `aw:text`, then `aw:description`. Its `aw:language` is padded with spaces: ask with `STRSTARTS(?language, "fr")`.

## Not covered

System logs, password hashes, and the tables of documents, pictures and drawings. Also login names, national ID numbers, card numbers, expiry dates and approval codes, XML, geography and tree columns, columns that are empty or zero in every row, and bookkeeping such as `ModifiedDate`.

ScOWL-Nest has the licence of the data.
