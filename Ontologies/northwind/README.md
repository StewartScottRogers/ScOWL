# Northwind

Microsoft's small trading company, which sells food and drink. The ontology covers 11 of its 13 tables; the other two have no rows. The words start with `nw:`, which is `http://example.com/northwind/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `nw:Customer` | A company that orders | `Customers` | `nw:name`, `nw:country` |
| `nw:Supplier` | A company that Northwind buys from | `Suppliers` | `nw:name`, `nw:country` |
| `nw:Shipper` | A company that brings the orders | `Shippers` | `nw:name` |
| `nw:Employee` | A person who takes orders | `Employees`, `EmployeeTerritories` | `nw:firstName`, `nw:lastName`, `nw:country`, `nw:reportsTo`: an employee. `nw:sellsIn`: a territory |
| `nw:Territory` | A town, or a part of one | `Territories` | `nw:name`, `nw:inRegion` |
| `nw:Region` | A group of territories | `Region` | `nw:name` |
| `nw:Product` | A food or drink | `Products` | `nw:name`, `nw:suppliedBy`, `nw:inCategory`, `nw:listPrice`, `nw:unitsInStock`, `nw:discontinued` |
| `nw:Category` | A group of products | `Categories` | `nw:name` |
| `nw:Order` | One purchase | `Orders` | `nw:placedBy`: a customer. `nw:takenBy`: an employee. `nw:shippedWith`, `nw:orderDate`, `nw:requiredDate`, `nw:shippedDate`, `nw:freight` |
| `nw:OrderLine` | One product in one order | `Order Details` | `nw:partOf`: an order. `nw:product`, `nw:quantity`, `nw:priceAsked`, `nw:discount` |

`nw:Company` is a customer, a supplier or a shipper. It is a kind of thing that the tables do not name.

## What surprises people

- **There are two prices.** `nw:listPrice` is what a product costs now, and `nw:priceAsked` what it cost in that order. They differ on 658 of the 2,155 lines.
- **An order has no total.** It is price times quantity, less the discount, over its lines. ScOWL cannot multiply in a question yet, so ask for the parts and work it out.
- **An order that is not shipped has no shipped date** (21 orders), but it does have a shipper. Find these with `FILTER NOT EXISTS`.
- Customers, suppliers and shippers share `nw:name`. Say which you mean, with `a nw:Customer`.
- "Discontinued" does not mean sold out.
- Two territories are called New York. Count the territory, not its name.

ScOWL-Nest has the licence of the data.
