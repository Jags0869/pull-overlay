"use client";
import {useState,useEffect} from "react";
type Board={questions:number,answers:number,leaders:{place:number,name:string,questions:number,answers:number}[]};
export default function Scores(){
 const [data,set]=useState<Board|null>(null);
 const [state,status]=useState("Loading totals…");
 useEffect(()=>{
   let live=true;
   async function load(){
     try{
       const r=await fetch("/api/v1/stats");
       if(!r.ok)throw Error();
       const body=await r.json();
       if(live){set(body);status("Updated "+new Date().toLocaleTimeString([], {hour:"2-digit",minute:"2-digit"}));}
     }catch{if(live)status("Service unavailable. Retrying in one minute.");}
   }
   load();const t=setInterval(load,60000);return ()=>{live=false;clearInterval(t)};
 },[]);
 return <>
 <div className="numbers">{(["questions","answers"] as const).map(key=><div key={key}><strong>{data?data[key].toLocaleString():"…"}</strong>{key}</div>)}</div>
 <div className="heading"><h2>Leaderboard</h2><small>{state}</small></div>
 <table><thead><tr><th>#</th><th>Player</th><th>Questions</th><th>Answers</th></tr></thead>
 <tbody>{data?.leaders.map(row=><tr key={row.name}><td>{row.place}</td><td>{row.name}</td><td>{row.questions.toLocaleString()}</td><td>{row.answers.toLocaleString()}</td></tr>)}</tbody></table>
 {data&&!data.leaders.length&&<p className="empty">No ranked contributors yet. The first accepted contribution earns a spot.</p>}
 <p>Ranked by distinct answers contributed. Repeating the same answer to the same question counts once. Private contributions count toward the totals.</p>
 </>;
}
