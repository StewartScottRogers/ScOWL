# Sakila

The MySQL team's DVD rental shop. The ontology covers all 15 tables. The words start with `sk:`, which is `http://example.com/sakila/`.

| Class | What it is | Table | Properties |
|---|---|---|---|
| `sk:Film` | A film, not a disc | `film`, `film_category` | `sk:title`, `sk:inCategory`, `sk:inLanguage`, `sk:rating`, `sk:minutes`, `sk:rentalDays`, `sk:rentalPrice`, `sk:replacementCost`, `sk:description`, `sk:releaseYear`, `sk:specialFeatures` |
| `sk:Category`, `sk:Language` | A kind of film, and a language | `category`, `language` | `sk:name` |
| `sk:Actor` | A person who plays in films | `actor`, `film_actor` | `sk:firstName`, `sk:lastName`, `sk:playsIn`: a film |
| `sk:Copy` | One disc, which belongs to a store | `inventory` | `sk:copyOf`: a film. `sk:ownedBy`: a store |
| `sk:Store` | One of the two shops | `store` | `sk:managedBy`: a staff member. `sk:hasAddress` |
| `sk:StaffMember` | A person who works in a store | `staff` | `sk:firstName`, `sk:lastName`, `sk:worksIn`: a store. `sk:hasAddress`, `sk:email`, `sk:working` |
| `sk:Customer` | A person who rents | `customer` | `sk:firstName`, `sk:lastName`, `sk:memberOf`: a store. `sk:active`, `sk:hasAddress`, `sk:email`, `sk:joinedOn` |
| `sk:Rental` | One customer taking one copy home | `rental` | `sk:rentedBy`, `sk:ofCopy`, `sk:handledBy`: a staff member. `sk:rentedOn`, `sk:returnedOn` |
| `sk:Payment` | Money that a customer paid | `payment` | `sk:paidBy`, `sk:receivedBy`, `sk:forRental`, `sk:amount`, `sk:paidOn` |
| `sk:Address`, `sk:City`, `sk:Country` | Where somebody is | `address`, `city`, `country` | `sk:inCity`, `sk:inCountry`, `sk:name`, `sk:district`, `sk:phone`, `sk:street`, `sk:postalCode` |

`sk:Person` is an actor, a customer or a staff member. It is a kind of thing that the tables do not name.

## What surprises people

- **`sk:district` and `sk:phone` are a single space in every row** of ScOWL-Nest's data. Do not ask by them.
- **A rental is of a copy, not of a film.** Go from the rental through `sk:ofCopy` and `sk:copyOf`.
- **Two actors are both called SUSAN DAVIS.** Group by the actor, not by the name.
- **Titles and the names of actors and customers are in capitals.** Staff, cities, countries and categories are not.
- **A rental that is still out has no returned date** (183 rentals). Find these with `FILTER NOT EXISTS`.
- **Five payments belong to no rental**, so money per film or category is a little less than all the money.
- `sk:active` is the text "1" or "0", because that is what the table has.
- Two cities are called London, one of them in Canada.

Left out on purpose: the original language, which no film has, and the user names and passwords of the staff. Also not covered: the second line of an address, and the time of the last change to a row. ScOWL-Nest has the licence of the data.
