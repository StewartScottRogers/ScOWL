# Contoso

A made-up electronics retailer, from SQLBI's data generator. The ontology covers all 8 of its tables. It leaves out keys and codes, and columns that repeat another. The words start with `ct:`, which is `http://example.com/contoso/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `ct:Customer` | A person who can buy | `customer` | `ct:givenName`, `ct:surname`, `ct:gender`, `ct:street`, `ct:postalCode`, `ct:city`, `ct:state`, `ct:country`, `ct:continent`, `ct:birthday`, `ct:occupation`, `ct:company`, `ct:title`, `ct:middleInitial`, `ct:age`, `ct:vehicle`, `ct:latitude`, `ct:longitude`, `ct:customerFrom`, `ct:customerUntil` |
| `ct:Store` | A shop, or the online shop | `store` | `ct:name`, `ct:state`, `ct:country`, `ct:openDate`, `ct:closeDate`, `ct:status`, `ct:squareMeters` |
| `ct:Product` | One thing for sale | `product` | `ct:name`, `ct:brand`, `ct:manufacturer`, `ct:color`, `ct:category`, `ct:subcategory`, `ct:listPrice`, `ct:listCost`, `ct:weight`, `ct:weightUnit` |
| `ct:Order` | One purchase | `orders` | `ct:placedBy`: a customer. `ct:soldBy`: a store. `ct:orderedOn`: a day. `ct:orderDate`, `ct:deliveryDate`, `ct:currency` |
| `ct:OrderLine` | One product in one order | `orderrows`, `sales` | `ct:partOf`: an order. `ct:product`, `ct:quantity`, `ct:unitPrice`, `ct:netPrice`, `ct:unitCost`, `ct:rateToOrderCurrency` |
| `ct:Day` | A day of the calendar | `date` | `ct:date`, `ct:year`, `ct:month`, `ct:dayOfWeek`, `ct:workingDay`, `ct:quarter`, `ct:yearMonth`, `ct:monthNumber` |
| `ct:ExchangeRate` | A currency's worth on a day | `currencyexchange` | `ct:fromCurrency`, `ct:toCurrency`, `ct:rateDate`, `ct:rate` |

## What surprises people

- **Prices are in US dollars**, whatever `ct:currency` says. Multiply by `ct:rateToOrderCurrency` for what the customer paid.
- **A total of money can differ in its last digits between databases,** and ScOWL cannot round a total. Round each line: `SUM(ROUND(?price * ?quantity))`.
- **Adventure Works, Contoso, Fabrikam and Litware are each stored twice**, with and without spaces at the end. SQL Server and MariaDB take the two as one brand, the others as two, so a count by brand differs. Ask with `STRSTARTS(?brand, "Fabrikam")`.
- The category `"Cameras and camcorders "` ends in a space.
- More than half of the customers never ordered.
- Categories and brands are plain text, not things of their own.
- **Several stores share a name.** Do not group stores by `ct:name`.
- One store has a closing date but no `ct:status`.
- The subcategories `"Smart phones & PDAs "` and `"Touch Screen Phones "` end in a space.
- A store's `ct:country` is `Online` for the online shop.
- To group by year or month, go through `ct:orderedOn`.

ScOWL-Nest has the licence of the data.
