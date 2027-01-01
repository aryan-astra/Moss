import { WorkerEntrypoint } from "cloudflare:workers";
import { receive } from "./http.mjs";
import { pruneContacts } from "./contact.mjs";
import { dispatchMail } from "./mail.mjs";
import { pruneInsights, readInsights, readInsightsRange } from "./insights.mjs";
import * as inbox from "./inbox.mjs";

// Only an explicitly configured, trusted owner dashboard may bind this
// named RPC entrypoint. Do not expose these methods through a URL router.
export class MossDashboard extends WorkerEntrypoint {
  insights(days = 30, platform = "windows") { return readInsights(this.env.DB, days, Date.now(), platform); }
  insightsRange(query) { return readInsightsRange(this.env.DB, query); }
  ticketSummary(query) { return inbox.ticketSummary(this.env, query); }
  listTickets(query) { return inbox.listTickets(this.env, query); }
  listGroups(query) { return inbox.listGroups(this.env, query); }
  getTicket(query) { return inbox.getTicket(this.env, query); }
  setTicketStatus(query) { return inbox.setTicketStatus(this.env, query); }
  linkIssue(query) { return inbox.linkIssue(this.env, query); }
  groupTickets(query) { return inbox.groupTickets(this.env, query); }
  getAttachment(query) { return inbox.getAttachment(this.env, query); }
  deleteTicket(query) { return inbox.deleteTicket(this.env, query); }
}

export default {
  async fetch(request, env, ctx) {
    const response = await receive(request, env);
    if (response.status === 201 && env.MAIL_ENABLED === "true")
      ctx.waitUntil(dispatchMail(env));
    return response;
  },

  // No production trigger is installed by this project.
  async scheduled(_controller, env) {
    await Promise.all([dispatchMail(env), pruneContacts(env), pruneInsights(env.DB)]);
  }
};
