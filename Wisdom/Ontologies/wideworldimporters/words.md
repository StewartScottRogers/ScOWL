# Every word of Wide World Importers

Each class with the properties that are only its own. `→` gives the class that a property leads to. What a word means, and what to watch for, is in its comment in `ontology/`.

| Class | Properties |
|---|---|
| `wwi:BuyingGroup` | Only shared ones, below |
| `wwi:City` | `wwi:inState` → `wwi:StateProvince` |
| `wwi:Country` | `wwi:continent`, `wwi:region`, `wwi:formalName`, `wwi:isoCode`, `wwi:isoNumber`, `wwi:subregion` |
| `wwi:Customer` | `wwi:creditLimit`, `wwi:accountOpened`, `wwi:onCreditHold`, `wwi:standardDiscount`, `wwi:buyingGroup` → `wwi:BuyingGroup` |
| `wwi:CustomerCategory` | Only shared ones, below |
| `wwi:CustomerTransaction` | Only shared ones, below |
| `wwi:Invoice` | `wwi:invoiceFor` → `wwi:Order`, `wwi:invoicedTo` → `wwi:Customer`, `wwi:invoiceDate`, `wwi:accountsPerson` → `wwi:Person`, `wwi:packedBy` → `wwi:Person`, `wwi:creditNote`, `wwi:dryItems`, `wwi:chillerItems`, `wwi:deliveredAt`, `wwi:receivedBy`, `wwi:deliveryInstructions` |
| `wwi:InvoiceLine` | `wwi:lineProfit` |
| `wwi:Order` | `wwi:placedBy` → `wwi:Customer`, `wwi:backorder` → `wwi:Order`, `wwi:pickedBy` → `wwi:Person`, `wwi:backorderUndersupply` |
| `wwi:OrderLine` | `wwi:pickedQuantity` |
| `wwi:Person` | `wwi:employee`, `wwi:isSalesperson`, `wwi:preferredName`, `wwi:otherLanguages` |
| `wwi:PurchaseLine` | `wwi:orderedOuters`, `wwi:receivedOuters`, `wwi:pricePerOuter`, `wwi:lastReceiptDate` |
| `wwi:PurchaseOrder` | `wwi:orderedFrom` → `wwi:Supplier` |
| `wwi:RoomReading` | Only shared ones, below |
| `wwi:SpecialDeal` | `wwi:startDate`, `wwi:endDate`, `wwi:dealDescription`, `wwi:discountPercent`, `wwi:forGroup` → `wwi:BuyingGroup`, `wwi:forStockGroup` → `wwi:StockGroup` |
| `wwi:StateProvince` | `wwi:salesTerritory`, `wwi:code`, `wwi:inCountry` → `wwi:Country` |
| `wwi:StockGroup` | Only shared ones, below |
| `wwi:StockItem` | `wwi:suppliedBy` → `wwi:Supplier`, `wwi:inGroup` → `wwi:StockGroup`, `wwi:brand`, `wwi:hasColor`, `wwi:size`, `wwi:retailPrice`, `wwi:chilled`, `wwi:leadTimeDays`, `wwi:onHand`, `wwi:reorderLevel`, `wwi:binLocation`, `wwi:lastCost`, `wwi:stocktakeQuantity`, `wwi:targetStock`, `wwi:unitPackage`, `wwi:outerPackage`, `wwi:quantityPerOuter`, `wwi:barcode`, `wwi:weight`, `wwi:marketingComment`, `wwi:tags`, `wwi:customFields` |
| `wwi:StockMovement` | `wwi:movedAt` |
| `wwi:Supplier` | Only shared ones, below |
| `wwi:SupplierCategory` | Only shared ones, below |
| `wwi:SupplierTransaction` | `wwi:supplierInvoiceNumber` |
| `wwi:VehicleReading` | `wwi:vehicle` |

## Shared by several classes

`wwi:name`, `wwi:email`, `wwi:phone`, `wwi:website`, `wwi:paymentDays`, `wwi:street`, `wwi:postalCode`, `wwi:population`, `wwi:category`, `wwi:billedTo` → `wwi:Customer`, `wwi:primaryContact` → `wwi:Person`, `wwi:city` → `wwi:City`, `wwi:deliveryMethod`, `wwi:fax`, `wwi:unit`, `wwi:postalBox`, `wwi:postalTown`, `wwi:postalBoxCode`, `wwi:postalCity` → `wwi:City`, `wwi:alternateContact` → `wwi:Person`, `wwi:salesPerson` → `wwi:Person`, `wwi:orderDate`, `wwi:expectedDelivery`, `wwi:partOf`, `wwi:item` → `wwi:StockItem`, `wwi:quantity`, `wwi:unitPrice`, `wwi:taxRate`, `wwi:taxAmount`, `wwi:amount`, `wwi:ofCustomer` → `wwi:Customer`, `wwi:invoice` → `wwi:Invoice`, `wwi:transactionType`, `wwi:paymentMethod`, `wwi:transactionDate`, `wwi:outstanding`, `wwi:contactPerson` → `wwi:Person`, `wwi:customerOrderNumber`, `wwi:pickedAt`, `wwi:lineDescription`, `wwi:packageType`, `wwi:amountWithoutTax`, `wwi:finalizationDate`, `wwi:ofPurchase` → `wwi:PurchaseOrder`, `wwi:finalized`, `wwi:ofSupplier` → `wwi:Supplier`, `wwi:sensor`, `wwi:temperature`, `wwi:recordedAt`, `wwi:supplierReference`
