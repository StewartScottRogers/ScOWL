# AdventureWorks

Microsoft's sample bicycle maker, in the edition of 2022. The ontology covers who buys: 4 of its 71 tables. The words start with `aw:`, which is `http://example.com/adventureworks/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `aw:Party` | A person or an organisation. `aw:Person` and `aw:Store` are kinds of it | | `aw:name` |
| `aw:Person` | A human being | `Person.Person` | `aw:lastName`, which is also an `aw:name` |
| `aw:Store` | A shop that buys to sell again | `Sales.Store` | `aw:name` |
| `aw:Customer` | Someone who buys | `Sales.Customer` | `aw:buyer`: a party |
| `aw:Order` | One purchase | `Sales.SalesOrderHeader` | `aw:placedBy`: a customer. `aw:orderDate`, `aw:total` |

## What surprises people

- **A customer can have two buyers.** 635 customers are a person who buys for a store, so asking for the buyer's name gives two rows for each of their orders. Add `?buyer a aw:Store` for one.
- **A customer is not a person.** It is the role of buying. The names are on the buyer.
- A person's `aw:name` is only the last name, and many people share one.
- `aw:total` includes tax and freight.
- Products, employees and purchases are not covered yet. `scowl-nest describe sqlserver/adventureworks` lists every table.

ScOWL-Nest has the licence of the data.
