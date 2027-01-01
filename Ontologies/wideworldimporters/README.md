# Wide World Importers

Microsoft's sample wholesaler. The ontology covers 30 of its 48 tables. The words start with `wwi:`, which is `http://example.com/wideworldimporters/`.

| File in `ontology/` | What it covers |
|---|---|
| `company.ttl` | People, customers, suppliers and places |
| `sales.ttl` | Orders, invoices, payments and deals |
| `warehouse.ttl` | Products, stock, purchases and temperatures |

| Class | What it is | Main properties |
|---|---|---|
| `wwi:Customer` | A shop that buys | `wwi:name`, `wwi:category`, `wwi:buyingGroup`, `wwi:city` |
| `wwi:Person` | Staff and contacts | `wwi:name`, `wwi:otherLanguages` |
| `wwi:Order` | What a customer asks for | `wwi:placedBy`, `wwi:orderDate`, `wwi:salesPerson` |
| `wwi:Invoice` | What is charged | `wwi:invoiceFor`: an order. `wwi:invoicedTo`, `wwi:invoiceDate`, `wwi:deliveryInstructions` |
| `wwi:InvoiceLine` | A product on an invoice | `wwi:partOf`, `wwi:item`, `wwi:quantity`, `wwi:amount`, `wwi:lineProfit` |
| `wwi:StockItem` | A product | `wwi:name`, `wwi:suppliedBy`, `wwi:inGroup`, `wwi:onHand`, `wwi:hasColor`, `wwi:tags`, `wwi:customFields` |
| `wwi:PurchaseOrder` | What is bought | `wwi:orderedFrom`: a supplier. `wwi:orderDate` |
| `wwi:StockMovement` | Goods in or out | `wwi:item`, `wwi:quantity`, `wwi:movedAt`, `wwi:transactionType` |

[Every class and property](words.md) is listed on its own page.

## What surprises people

- **Everything is called `wwi:name`.** Say which you mean, with a class.
- **An order has no total,** and neither has an invoice. Add up `wwi:amount` of the invoice lines. Some orders have no invoice: for those, only `wwi:quantity * wwi:unitPrice` of the order lines gives a value, without tax.
- **`wwi:Order` is only sales.** Purchases are `wwi:PurchaseOrder`.
- **`wwi:item`, `wwi:quantity` and `wwi:partOf` are shared** by several kinds of line. Say the class.
- **A stock movement's quantity is negative** when goods leave.
- A transaction's `wwi:amount` is negative for a payment from a customer.
- Who is invoiced and who pays can differ: `wwi:invoicedTo` and `wwi:billedTo`.
- Many cities share a name.
- **Tags, other languages and custom fields are JSON in one text.** Find a value with `CONTAINS`.
- **A customer or supplier has two addresses.** `wwi:city`, `wwi:street` and `wwi:postalCode` are for delivery. `wwi:postalCity`, `wwi:postalBox` and `wwi:postalBoxCode` are for letters.
- **Several people are on a sale:** `wwi:salesPerson`, `wwi:contactPerson`, `wwi:pickedBy` (order) and `wwi:packedBy` (invoice).

## Not covered

The 17 `_Archive` tables, which hold old versions of rows, and `Application.SystemParameters`. Also bank details, passwords, logon names, pictures, map shapes, long notes, raw sensor data, columns that are empty in every row, and bookkeeping such as `LastEditedWhen`.

ScOWL-Nest has the licence of the data.
