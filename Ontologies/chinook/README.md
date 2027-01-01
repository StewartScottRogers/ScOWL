# Chinook

A made-up music store. The ontology covers all 11 tables, and every column but fax numbers. The words start with `ch:`, which is `http://example.com/chinook/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `ch:Artist` | A band, an orchestra or a person | `Artist` | `ch:name` |
| `ch:Album` | Tracks published together | `Album` | `ch:name`, `ch:madeBy`: an artist |
| `ch:Track` | A recording for sale | `Track` | `ch:name`, `ch:onAlbum`, `ch:genre`, `ch:composer`, `ch:milliseconds`, `ch:bytes`, `ch:price`, `ch:mediaType`: a media type |
| `ch:MediaType` | The kind of file | `MediaType` | `ch:name` |
| `ch:Genre` | A kind of music | `Genre` | `ch:name` |
| `ch:Playlist` | Tracks that go together | `Playlist`, `PlaylistTrack` | `ch:name`, `ch:contains`: a track |
| `ch:Employee` | A person who works here | `Employee` | `ch:firstName`, `ch:lastName`, `ch:country`, `ch:street`, `ch:postalCode`, `ch:city`, `ch:state`, `ch:email`, `ch:phone`, `ch:jobTitle`, `ch:birthDate`, `ch:hireDate`, `ch:reportsTo`: an employee |
| `ch:Customer` | A person who buys | `Customer` | `ch:firstName`, `ch:lastName`, `ch:country`, `ch:street`, `ch:postalCode`, `ch:city`, `ch:state`, `ch:email`, `ch:phone`, `ch:company`, `ch:helpedBy`: an employee |
| `ch:Invoice` | One purchase | `Invoice` | `ch:billedTo`: a customer. `ch:invoiceDate`, `ch:total`, `ch:billingStreet`, `ch:billingPostalCode`, `ch:billingCity`, `ch:billingState`, `ch:billingCountry` |
| `ch:Sale` | One line of an invoice | `InvoiceLine` | `ch:onInvoice`, `ch:sold`: a track. `ch:quantity`, `ch:salePrice` |

`ch:Person` is an employee or a customer.

## What surprises people

- **`ch:total` belongs to the invoice.** Adding it up in a question that also has `ch:Sale` counts an invoice once for every line.
- **Many tracks have no composer** (977 of 3,503), and the general manager reports to nobody. Put `OPTIONAL` around those, or the rows disappear.
- **Two playlists can have the same name.** There are two named Music with 3,290 tracks each. Group by the playlist as well as its name.
- 71 artists have no album.
- A track can also be an episode of a television series.
- **Two prices.** `ch:salePrice` is what a sale charged; `ch:price` is what the track costs now. Revenue is `ch:salePrice * ch:quantity`.
- Many customers have no company or state. Put `OPTIONAL` around those.

The same ontology works on every database in `database.txt`, and the check asks every question on each.
