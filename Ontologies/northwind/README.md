# Northwind

Microsoft's small trading company, which sells food and drink. The ontology covers 11 of its 13 tables; the other two have no rows. It leaves out fax numbers, photo paths and home pages. The words start with `nw:`, which is `http://example.com/northwind/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `nw:Customer` | A company that orders | `Customers` | `nw:name`, `nw:country`, `nw:street`, `nw:postalCode`, `nw:city`, `nw:stateOrRegion`, `nw:phone`, `nw:contactName`, `nw:contactTitle` |
| `nw:Supplier` | A company that Northwind buys from | `Suppliers` | The same as a customer |
| `nw:Shipper` | A company that brings the orders | `Shippers` | `nw:name`, `nw:phone` |
| `nw:Employee` | A person who takes orders | `Employees`, `EmployeeTerritories` | `nw:firstName`, `nw:lastName`, `nw:country`, `nw:reportsTo`: an employee. `nw:sellsIn`: a territory. `nw:jobTitle`, `nw:courtesyTitle`, `nw:birthDate`, `nw:hireDate`, `nw:city`, `nw:stateOrRegion`, `nw:phone`, `nw:extension`, `nw:notes` |
| `nw:Territory` | A town, or a part of one | `Territories` | `nw:name`, `nw:inRegion` |
| `nw:Region` | A group of territories | `Region` | `nw:name` |
| `nw:Product` | A food or drink | `Products` | `nw:name`, `nw:suppliedBy`, `nw:inCategory`, `nw:listPrice`, `nw:unitsInStock`, `nw:unitsOnOrder`, `nw:reorderLevel`, `nw:quantityPerUnit`, `nw:discontinued` |
| `nw:Category` | A group of products | `Categories` | `nw:name`, `nw:description` |
| `nw:Order` | One purchase | `Orders` | `nw:placedBy`: a customer. `nw:takenBy`: an employee. `nw:shippedWith`, `nw:orderDate`, `nw:requiredDate`, `nw:shippedDate`, `nw:freight`, `nw:shipName`, `nw:shipStreet`, `nw:shipPostalCode`, `nw:shipCity`, `nw:shipStateOrRegion`, `nw:shipCountry` |
| `nw:OrderLine` | One product in one order | `Order Details` | `nw:partOf`: an order. `nw:product`, `nw:quantity`, `nw:priceAsked`, `nw:discount` |

`nw:Company` is a customer, a supplier or a shipper. It is a kind of thing that the tables do not name.

## What surprises people

- **There are two prices.** `nw:listPrice` is what a product costs now, and `nw:priceAsked` what it cost in that order. They differ on 658 of the 2,155 lines.
- **An order has no total.** It is price times quantity, less the discount, over its lines. Work it out in the question: `SUM(?price * ?quantity * (1 - ?discount))`.
- ScOWL cannot round a total: `ROUND(SUM(...))` is refused. Ask for the sum as it is.
- **An order that is not shipped has no shipped date** (21 orders), but it does have a shipper. Find these with `FILTER NOT EXISTS`.
- Customers, suppliers and shippers share `nw:name`. Say which you mean, with `a nw:Customer`.
- "Discontinued" does not mean sold out.
- Two territories are called New York. Count the territory, not its name.

ScOWL-Nest has the licence of the data.
