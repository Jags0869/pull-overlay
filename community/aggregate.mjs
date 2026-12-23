import assert from "node:assert/strict";

const tiers = ["Plankton", "Too Clever", "Schooler", "Rare", "Deep Cut", "One in a Krillion"];
const title = "[Pull] Answer report";
const key = s => s.normalize().toLowerCase().replace(/[^\p{L}\p{N}+#]+/gu, " ").trim();

function safe(s, limit) {
  return s.length && s.length <= limit && key(s) &&
    !/[\p{C}<>@|`\\]|https?:|www\.|sk-[\w-]{8}|github_pat_|ghp_|\d{9}/iu.test(s);
}

function parse(issue) {
  if (issue.title !== title || issue.state !== "open" || issue.pull_request ||
      issue.user?.type !== "User" || !issue.user.id || !issue.body || issue.body.length > 4000 ||
      issue.labels?.some(l => ["spam", "invalid"].includes(l.name))) return [];
  const lines = issue.body.trim().split(/\r?\n/);
  if (lines.length > 12 || lines.shift() !== "```text" || lines.pop() !== "```") return [];
  const rows = [];
  for (const line of lines) {
    const fields = line.split("|").map(s => s.trim());
    if (fields.length !== 3) return [];
    const [question, answer, name] = fields;
    const tier = tiers.indexOf(name);
    if (!safe(question, 240) || !safe(answer, 100) || tier < 0) return [];
    rows.push({question, answer, tier});
  }
  return rows;
}

function aggregate(issues) {
  const votes = new Map();
  // Newer report numbers supersede older votes from the same user.
  for (const issue of issues.sort((a,b) => a.number - b.number)) {
    for (const row of parse(issue)) {
      const id = key(row.question) + "|" + key(row.answer);
      if (!votes.has(id)) votes.set(id, new Map());
      votes.get(id).set(issue.user.id, row);
    }
  }
  const result = [];
  for (const users of votes.values()) {
    const rows = [...users.values()];
    const counts = tiers.map((_, i) => rows.filter(r => r.tier === i).length);
    const n = Math.max(...counts);
    if (2*n <= rows.length) continue;
    const winner = rows.find(r => r.tier === counts.indexOf(n));
    result.push({...winner, votes:n, total:rows.length});
  }
  return result;
}

async function api(route, data) {
  const response = await fetch("https://api.github.com/repos/Jags0869/pull-overlay/" + route, {
    headers: {Authorization: "Bearer " + process.env.GH_TOKEN, Accept: "application/vnd.github+json"},
    method: data ? "PUT" : "GET", body: data ? JSON.stringify(data) : undefined
  });
  if (!response.ok) throw new Error("GitHub HTTP " + response.status);
  return response.json();
}

async function publish() {
  const issues = [];
  for (let page=1;;page++) {
    const batch = await api("issues?state=open&sort=created&direction=asc&per_page=100&page="+page);
    issues.push(...batch);
    if (batch.length < 100) break;
  }
  const rows = aggregate(issues);
  const content = Buffer.from(JSON.stringify(rows)+"\n");
  if (content.length > 8000000) throw new Error("Snapshot exceeds client limit");
  const file = await api("contents/answers.json?ref=community");
  const {createHash} = await import("node:crypto");
  const sha = createHash("sha1").update("blob "+content.length+"\0").update(content).digest("hex");
  if (file.sha !== sha) await api("contents/answers.json", {
    branch:"community", message:"Refresh shared answer votes", sha:file.sha, content:content.toString("base64")
  });
  console.log("Shared answers:",rows.length);
}

if (process.argv.includes("--test")) {
  const report = (number,id,tier) => ({number,user:{id,type:"User"},state:"open",title,
    body:"```text\nName a country? | Tuvalu | "+tier+"\n```"});
  const a=report(1,1,"Rare"), b=report(2,1,"Deep Cut"), c=report(3,2,"Rare");
  assert.equal(aggregate([a,b])[0].tier,4);
  assert.deepEqual(aggregate([a,b,c]),[]);
  assert.equal(aggregate([a,b,c,report(4,3,"Rare")])[0].votes,2);
  assert.deepEqual(aggregate([{...a,state:"closed"},{...b,labels:[{name:"invalid"}]},report(4,4,"fake")]),[]);
  assert.deepEqual(aggregate([{...a,body:a.body.replace("Tuvalu","https://example.org")}]),[]);
  console.log("Vote tests passed");
}
if (process.argv.includes("--publish")) await publish();
