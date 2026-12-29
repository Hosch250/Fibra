// Returns the same object from each mount, which a module may do.
const shared = { commands: { ping: () => "pong" } };
export const mount = () => shared;
