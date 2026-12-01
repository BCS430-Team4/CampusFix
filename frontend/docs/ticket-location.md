# Report map pins

The optional map picker on `/report` accepts a click, a drag, or keyboard panning followed by **Place pin at center**. **Use this location** applies the choice to the draft. Cancel or Escape keeps the previous selection. Students can change or remove the pin before submitting.

The ticket API accepts a nullable latitude and longitude, in decimal degrees. Both coordinates belong to the issue. A student can report an outdoor spot without selecting a building. Building and room stay independent of the pin. Opening a ticket in a second browser retrieves the same coordinates from the server.

The campus map uses a ticket's pin when present and can group reports at known buildings when a report has no pin. Mapping uses Leaflet and OpenStreetMap. If map tiles are unavailable, the ticket lists and saved coordinates remain accessible.

Pins from browser-only demo reports were never submitted to the server. They cannot be reconstructed from a building name or room.
