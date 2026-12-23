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
  if(path!=="/api/v1/vote" || req.method!=="POST")return new Response(null,{status:404});
  const bad=()=>Response.json({error:"Invalid vote"},{status:400});
  if(!req.headers.get("content-type")?.startsWith("application/json") ||
     Number(req.headers.get("content-length")??"9999")>1800)return bad();
  const v=await req.json<any>().catch(()=>null);
  if(!v||typeof v.question!=="string"||!hex.test(v.question)||
     typeof v.voter!=="string"||!hex.test(v.voter)||
     !Number.isInteger(v.tier)||v.tier< -1||v.tier>5||
     typeof v.answer!=="string"||v.answer.length>72||
     !/^[\p{L}\p{M}\p{N} .&'’#+,\-]+$/u.test(v.answer)||
     /sk-|ghp|github_pat|www\.|\d{6}|[a-z\d]{30}/i.test(v.answer))return bad();
  const answer=v.answer.normalize().replace(/\s+/g," ").trim();
  const key=answer.toLowerCase().replace(/[^\p{L}\p{N}+#]+/gu," ").trim();
  if(answer.length>72||!key||key.split(" ").length>8||!/[\p{L}]/u.test(key))return bad();
  const minute=Math.floor(Date.now()/60000);
  const bucket=await hash(minute+"|"+(req.headers.get("CF-Connecting-IP")||"shared"));
  const limit=await db.prepare("INSERT INTO limits VALUES(?,?,1) ON CONFLICT(bucket) DO UPDATE SET hits=hits+1 RETURNING hits").bind(bucket,minute).first<{hits:number}>();
  if(!limit||limit.hits>90)return new Response(null,{status:429});
  const id=await hash(v.question+"|"+v.voter);
  const write=v.tier===-1?
    db.prepare("DELETE FROM votes WHERE question=? AND answer_key=? AND voter=?").bind(v.question,key,id):
    db.prepare("INSERT INTO votes VALUES(?,?,?,?,?,?) ON CONFLICT(question,answer_key,voter) DO UPDATE SET tier=excluded.tier,answer=excluded.answer,changed=excluded.changed")
      .bind(v.question,key,id,answer,v.tier,Date.now());
  await db.batch([write, db.prepare("DELETE FROM limits WHERE minute<?").bind(minute-2)]);
  return Response.json({accepted:true});
}
