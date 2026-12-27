# Chinook

A made-up music store. The ontology covers all of it but the files' formats and the contact details: 10 of its 11 tables. The words start with `ch:`, which is `http://example.com/chinook/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `ch:Artist` | A band, an orchestra or a person | `Artist` | `ch:name` |
| `ch:Album` | Tracks published together | `Album` | `ch:name`, `ch:madeBy`: an artist |
| `ch:Track` | A recording for sale | `Track` | `ch:name`, `ch:onAlbum`, `ch:genre`, `ch:composer`, `ch:milliseconds` |
| `ch:Genre` | A kind of music | `Genre` | `ch:name` |
| `ch:Playlist` | Tracks that go together | `Playlist`, `PlaylistTrack` | `ch:name`, `ch:contains`: a track |
| `ch:Employee` | A person who works here | `Employee` | `ch:firstName`, `ch:lastName`, `ch:country`, `ch:reportsTo`: an employee |
| `ch:Customer` | A person who buys | `Customer` | `ch:firstName`, `ch:lastName`, `ch:country`, `ch:helpedBy`: an employee |
| `ch:Invoice` | One purchase | `Invoice` | `ch:billedTo`: a customer. `ch:invoiceDate`, `ch:total` |
| `ch:Sale` | One line of an invoice | `InvoiceLine` | `ch:onInvoice`, `ch:sold`: a track. `ch:quantity` |

`ch:Person` is an employee or a customer.

## What surprises people

- **`ch:total` belongs to the invoice.** Adding it up in a question that also has `ch:Sale` counts an invoice once for every line.
- **Many tracks have no composer** (977 of 3,503), and the general manager reports to nobody. Put `OPTIONAL` around those, or the rows disappear.
- **Two playlists can have the same name.** There are two named Music with 3,290 tracks each. Group by the playlist as well as its name.
- 71 artists have no album.
- A track is also an episode of a television series.

The same ontology works on SQLite and on SQL Server, and the check asks every question on both. ScOWL-Nest also has Chinook on PostgreSQL, which ScOWL cannot read yet.
