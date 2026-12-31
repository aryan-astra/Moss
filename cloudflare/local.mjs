import { startLocal } from "./runtime.mjs";

const port = Number(process.env.MOSS_LOCAL_PORT ?? 8787);
if (!Number.isInteger(port) || port < 1024 || port > 65535) throw new Error("Invalid local port");
const { runtime, url } = await startLocal({ port, persist: true });
console.log("Moss local service ready at " + url.origin + ". Email disabled. Stop with Ctrl+C.");
async function close() {
  await runtime.dispose();
  process.exitCode = 0;
}
process.once("SIGINT", close);
process.once("SIGTERM", close);
