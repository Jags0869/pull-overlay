const hash = async (s:string) => {
  const buf = await crypto.subtle.digest("SHA-256",new TextEncoder().encode(s));
  return Array.from(new Uint8Array(buf), b=>b.toString(16).padStart(2,"0")).join("");
};
const hex = /^[a-f0-9]{64}$/;
const snapshot = `WITH by_tier AS (
  SELECT question,answer_key,tier,min(answer) answer,count(*) votes,max(changed) recent
  FROM votes GROUP BY question,answer_key,tier
), totals AS (
  SELECT *,sum(votes) OVER (PARTITION BY question,answer_key) total FROM by_tier
) SELECT question,answer,tier,votes,total FROM totals WHERE votes*2>total
  ORDER BY votes DESC,recent DESC LIMIT 15000`;
export async function api(req:Request,db:D1Database) {
  const path=new URL(req.url).pathname;
  if(path==="/api/v1/answers" && req.method==="GET"){
    const rows=await db.prepare(snapshot).all();
    return Response.json(rows.results,{headers:{"cache-control":"public, max-age=60"}});
  }
  if(path==="/api/v1/stats" && req.method==="GET")return stats(db);
  const isProfile=path==="/api/v1/profile";
  if((!isProfile&&path!=="/api/v1/vote") || req.method!=="POST")return new Response(null,{status:404});
  const bad=()=>Response.json({error:"Invalid vote"},{status:400});
  if(!req.headers.get("content-type")?.startsWith("application/json") ||
     Number(req.headers.get("content-length")??"9999")>(isProfile?8500:1800))return bad();
  const v=await req.json<any>().catch(()=>null);
  const minute=Math.floor(Date.now()/60000);
  const bucket=await hash(minute+"|"+(req.headers.get("CF-Connecting-IP")||"shared"));
  const limit=await db.prepare("INSERT INTO limits VALUES(?,?,1) ON CONFLICT(bucket) DO UPDATE SET hits=hits+1 RETURNING hits").bind(bucket,minute).first<{hits:number}>();
  if(!limit||limit.hits>90)return new Response(null,{status:429});
  if(isProfile)return profile(v,db);
  if(!v||typeof v.question!=="string"||!hex.test(v.question)||
     typeof v.voter!=="string"||!hex.test(v.voter)||
     !Number.isInteger(v.tier)||v.tier< -1||v.tier>5||
     typeof v.answer!=="string"||v.answer.length>72||
     !/^[\p{L}\p{M}\p{N} .&'’#+,\-]+$/u.test(v.answer)||
     /sk-|ghp|github_pat|www\.|\d{6}|[a-z\d]{30}/i.test(v.answer))return bad();
  const answer=v.answer.normalize().replace(/\s+/g," ").trim();
  const key=answer.toLowerCase().replace(/[^\p{L}\p{N}+#]+/gu," ").trim();
  if(answer.length>72||!key||key.split(" ").length>8||!/[\p{L}]/u.test(key))return bad();
  const id=await hash(v.question+"|"+v.voter);
  const write=v.tier===-1?
    db.prepare("DELETE FROM votes WHERE question=? AND answer_key=? AND voter=?").bind(v.question,key,id):
    db.prepare("INSERT INTO votes VALUES(?,?,?,?,?,?) ON CONFLICT(question,answer_key,voter) DO UPDATE SET tier=excluded.tier,answer=excluded.answer,changed=excluded.changed")
      .bind(v.question,key,id,answer,v.tier,Date.now());
  const batch=[write,db.prepare("DELETE FROM limits WHERE minute<?").bind(minute-2)];
  if(v.tier!==-1&&validToken(v.player)){
    batch.push(db.prepare("INSERT OR IGNORE INTO links(voter,player) SELECT ?,id FROM players WHERE id=?")
      .bind(id,await hash("player|"+v.player)));
  }
  await db.batch(batch);
  return Response.json({accepted:true});
}
const scoreSQL = `WITH scores AS (
  SELECT p.name, count(DISTINCT v.question) questions,
         count(DISTINCT v.question || ':' || v.answer_key) answers
  FROM votes v JOIN links l ON l.voter=v.voter JOIN players p ON p.id=l.player
  WHERE v.changed>=p.since GROUP BY p.id
) SELECT rank() OVER (ORDER BY answers DESC) AS place, name, questions, answers
  FROM scores ORDER BY answers DESC,questions DESC,name COLLATE NOCASE LIMIT 100`;
async function stats(db:D1Database) {
  const [counts,board]=await db.batch([
    db.prepare("SELECT count(DISTINCT question) questions,count(*) answers FROM (SELECT DISTINCT question,answer_key FROM votes)"),
    db.prepare(scoreSQL)
  ]);
  return Response.json({...counts.results[0],leaders:board.results},{headers:{"cache-control":"no-store"}});
}
const validToken=(s:unknown)=>typeof s==="string"&&hex.test(s);
async function profile(v:any,db:D1Database){
  const bad=()=>Response.json({error:"Invalid profile"},{status:400});
  if(!validToken(v?.token))return bad();
  const id=await hash("player|"+v.token);
  if(v.leave===true){
    await db.batch([db.prepare("DELETE FROM links WHERE player=?").bind(id),db.prepare("DELETE FROM players WHERE id=?").bind(id)]);
    return Response.json({ok:true});
  }
  if(typeof v.name!=="string"||!/^[A-Za-z0-9_]{3,18}$/.test(v.name)||!Array.isArray(v.proofs)||v.proofs.length>40||
     !v.proofs.every((p:any)=>validToken(p?.question)&&validToken(p?.voter)))return bad();
  const ids=await Promise.all(v.proofs.map((p:any)=>hash(p.question+"|"+p.voter)));
  try {
    const write=db.prepare("INSERT INTO players(id,name,handle,since) VALUES(?,?,?,?) ON CONFLICT(id) DO UPDATE SET name=excluded.name,handle=excluded.handle").bind(id,v.name,v.name.toLowerCase(),v.futureOnly===true?Date.now():0);
    const claims=ids.map((voter,i)=>db.prepare("INSERT OR IGNORE INTO links(voter,player) SELECT ?,? WHERE EXISTS(SELECT 1 FROM votes WHERE question=? AND voter=?)")
      .bind(voter,id,v.proofs[i].question,voter));
    await db.batch([write,...claims]);
  } catch(err) {
    if(String(err).includes("UNIQUE"))return Response.json({error:"Nickname taken"},{status:409});
    throw err;
  }
  return Response.json({ok:true});
}
