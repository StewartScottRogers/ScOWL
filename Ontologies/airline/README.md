# Airline

Three months of flights and bookings, about 11 million rows, from Postgres Professional. It is on PostgreSQL only. The words start with `air:`, which is `http://example.com/airline/`.

| Class | What it is | Table or view | Properties |
|---|---|---|---|
| `air:Airport` | A place to fly from and to | `airports` (view) | `air:code`, `air:name`, `air:city`, `air:country`, `air:timeZone` |
| `air:AirplaneModel` | A type of airplane | `airplanes` (view) | `air:code`, `air:name`, `air:range`, `air:speed` |
| `air:Seat` | A seat in a model | `seats` | `air:inModel`, `air:seatNumber`, `air:fareClass` |
| `air:Flight` | One departure on one day | `timetable` (view) | `air:routeNumber`, `air:departsFrom` and `air:arrivesAt`: airports. `air:flownWith`: a model. `air:status`, `air:scheduledDeparture`, `air:scheduledArrival`, `air:departedAt`, `air:arrivedAt` |
| `air:Booking` | One purchase | `bookings` | `air:reference`, `air:bookedAt`, `air:totalPrice` |
| `air:Ticket` | One passenger, one direction | `tickets` | `air:inBooking`, `air:passengerName` |
| `air:Trip` | One ticket on one flight | `segments` | `air:forTicket`, `air:onFlight`, `air:fareClass`, `air:price` |
| `air:BoardingPass` | What a passenger gets at check-in | `boarding_passes` | `air:forTicket`, `air:onFlight`, `air:seatNumber`, `air:boardingNumber` |

## What surprises people

- **It is large: 3.9 million trips.** Start from one flight, one booking or one ticket. A question over all the trips takes long.
- **A route number is not a flight.** Many flights share one, and 190 of the 704 routes change their airplane model from month to month. Ask the flight for its model.
- **The data stops in the middle of things.** Flights are planned until the end of January 2026, but about half have not left yet. Those have no `air:departedAt`, and many of their trips have no boarding pass.
- **5,428 of the 5,501 airports have no route.** Count flights, not airports.
- All times are in UTC. `air:timeZone` tells you the local time, but ScOWL cannot convert it.
- The data does not say in which currency the prices are.

Left out: the routes as things of their own, because their days and periods are types that only PostgreSQL has. Also the places of airports on the map, the numbers of the passengers' documents, and when somebody boarded. Names are in English; the database has them in Russian as well. ScOWL-Nest has the licence of the data.
