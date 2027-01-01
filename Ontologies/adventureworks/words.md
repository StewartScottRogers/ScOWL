# Every word of AdventureWorks

Each class with the properties that are only its own. `→` gives the class that a property leads to. What a word means, and what to watch for, is in its comment in `ontology/`.

| Class | Properties |
|---|---|
| `aw:Address` | `aw:street`, `aw:city`, `aw:postalCode`, `aw:inState` → `aw:StateProvince`, `aw:street2` |
| `aw:AddressUse` | `aw:addressOf` → `aw:Party`, `aw:usedAddress` → `aw:Address`, `aw:addressType` |
| `aw:Assignment` | `aw:department` → `aw:Department`, `aw:onShift` |
| `aw:Candidate` | Only shared ones, below |
| `aw:Card` | `aw:cardOwner` → `aw:Person`, `aw:cardType` |
| `aw:CartItem` | `aw:cartNumber`, `aw:addedDate` |
| `aw:Category` | Only shared ones, below |
| `aw:Component` | `aw:assembly` → `aw:Product`, `aw:part` → `aw:Product`, `aw:perAssembly`, `aw:level` |
| `aw:Contact` | `aw:contactFor` → `aw:Party`, `aw:contactPerson` → `aw:Person`, `aw:roleType` |
| `aw:CostRecord` | Only shared ones, below |
| `aw:Country` | `aw:currency` |
| `aw:Customer` | `aw:buyer` → `aw:Party` |
| `aw:Department` | `aw:departmentGroup` |
| `aw:Employee` | `aw:jobTitle`, `aw:hireDate`, `aw:birthDate`, `aw:gender`, `aw:salaried`, `aw:vacationHours`, `aw:sickLeaveHours`, `aw:maritalStatus`, `aw:current`, `aw:organizationLevel` |
| `aw:ExchangeRate` | `aw:fromCurrency`, `aw:toCurrency`, `aw:averageRate`, `aw:rateDate`, `aw:endOfDayRate` |
| `aw:Location` | `aw:costRate`, `aw:availability` |
| `aw:Offer` | `aw:discountPercent`, `aw:offerType`, `aw:offeredOn` → `aw:Product`, `aw:offerGroup` |
| `aw:Operation` | `aw:stepOf` → `aw:WorkOrder`, `aw:plannedCost`, `aw:scheduledStartDate`, `aw:scheduledEndDate`, `aw:actualStartDate`, `aw:actualEndDate`, `aw:resourceHours` |
| `aw:Order` | `aw:placedBy` → `aw:Customer`, `aw:orderDate`, `aw:total`, `aw:orderNumber`, `aw:orderStatus`, `aw:customerOrderNumber`, `aw:online`, `aw:subTotal`, `aw:tax`, `aw:freight`, `aw:shipTo` → `aw:Address`, `aw:billTo` → `aw:Address`, `aw:rate` → `aw:ExchangeRate`, `aw:becauseOf`, `aw:paidWith` → `aw:Card` |
| `aw:OrderLine` | `aw:partOf` → `aw:Order`, `aw:offer` → `aw:Offer`, `aw:discount`, `aw:trackingNumber` |
| `aw:Party` | `aw:name`, `aw:address` → `aw:Address` |
| `aw:PayRate` | `aw:hourlyRate`, `aw:payFrequency` |
| `aw:Person` | `aw:lastName`, `aw:firstName`, `aw:personType`, `aw:email`, `aw:phone`, `aw:title`, `aw:middleName`, `aw:suffix`, `aw:emailPromotion` |
| `aw:PhoneEntry` | `aw:phoneOf` → `aw:Person`, `aw:phoneNumber`, `aw:phoneType` |
| `aw:PriceRecord` | Only shared ones, below |
| `aw:Product` | `aw:productNumber`, `aw:color`, `aw:madeHere`, `aw:finishedGood`, `aw:sellStartDate`, `aw:sellEndDate`, `aw:size`, `aw:weight`, `aw:weightUnit`, `aw:inSubcategory` → `aw:Subcategory`, `aw:safetyStockLevel`, `aw:reorderPoint`, `aw:daysToManufacture`, `aw:productLine`, `aw:productClass`, `aw:style`, `aw:sizeUnit` |
| `aw:ProductModel` | Only shared ones, below |
| `aw:PurchaseLine` | `aw:lineOfPurchase` → `aw:PurchaseOrder`, `aw:receivedQuantity`, `aw:rejectedQuantity` |
| `aw:PurchaseOrder` | `aw:orderedFrom` → `aw:Vendor`, `aw:orderedBy` → `aw:Employee`, `aw:purchaseDate`, `aw:purchaseTotal`, `aw:purchaseStatus`, `aw:purchaseSubTotal`, `aw:purchaseTax`, `aw:purchaseFreight` |
| `aw:Quota` | `aw:quota` |
| `aw:Review` | `aw:rating`, `aw:reviewerName`, `aw:reviewDate`, `aw:comments`, `aw:reviewerEmail` |
| `aw:SalesPerson` | `aw:commission`, `aw:currentQuota`, `aw:bonus` |
| `aw:StateProvince` | `aw:stateCode`, `aw:onlyStateOfCountry` |
| `aw:Stock` | `aw:shelf`, `aw:bin` |
| `aw:Store` | Only shared ones, below |
| `aw:Subcategory` | `aw:inCategory` → `aw:Category` |
| `aw:Supply` | `aw:suppliedBy` → `aw:Vendor`, `aw:leadTimeDays`, `aw:lastReceiptCost`, `aw:lastReceiptDate`, `aw:onOrderQuantity` |
| `aw:TaxRate` | `aw:taxPercent`, `aw:taxedIn` → `aw:StateProvince`, `aw:taxType` |
| `aw:Territory` | `aw:territoryGroup` |
| `aw:TerritoryAssignment` | Only shared ones, below |
| `aw:Transaction` | `aw:transactionType`, `aw:transactionDate`, `aw:referenceNumber`, `aw:referenceLineNumber` |
| `aw:Translation` | `aw:translationOf` → `aw:ProductModel`, `aw:language`, `aw:text` |
| `aw:Vendor` | `aw:creditRating`, `aw:preferred`, `aw:active`, `aw:webService` |
| `aw:WorkOrder` | `aw:scrapped`, `aw:scrapReason`, `aw:scrappedFor` |

## Shared by several classes

`aw:employee` → `aw:Employee`, `aw:shift`, `aw:inCountry` → `aw:Country`, `aw:inTerritory` → `aw:Territory`, `aw:contactRole`, `aw:salesPerson` → `aw:SalesPerson`, `aw:salesYearToDate`, `aw:startTime`, `aw:endTime`, `aw:salesLastYear`, `aw:thingName`, `aw:listPrice`, `aw:standardCost`, `aw:model` → `aw:ProductModel`, `aw:description`, `aw:about` → `aw:Product`, `aw:at` → `aw:Location`, `aw:quantity`, `aw:startDate`, `aw:endDate`, `aw:actualCost`, `aw:minimumQuantity`, `aw:maximumQuantity`, `aw:unit`, `aw:stockedQuantity`, `aw:shipMethod`, `aw:accountNumber`, `aw:unitPrice`, `aw:lineTotal`, `aw:shipDate`, `aw:shippedBy`, `aw:dueDate`, `aw:reasonType`, `aw:shipBase`, `aw:shipRate`
