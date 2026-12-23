import Scores from "./scores";
export default function Home(){
 return <main>
  <header><img src="/pull.png" width="64" height="64" alt=""/><h1>Pull community</h1></header>
  <Scores/>
  <section><h2>Your leaderboard name</h2>
  <p>Pull 1.6.1 automatically assigns a random nickname. Change it in <b>Settings</b> and select <b>Save</b>. Your nickname, rank and counts appear publicly once you contribute and qualify for the top 100. Choose <b>Stats → Leave</b> to opt out. Your votes stay in the database.</p>
  <p>Auto-contribute shares matching answers, tiers, question fingerprints and per-question voter codes. Joining also links your votes to a private leaderboard identifier. No GitHub account required.</p>
  <a href="https://github.com/Jags0869/pull-overlay/releases/latest">Get Pull for Windows</a> · <a href="https://github.com/Jags0869/pull-overlay/blob/main/API.md">Data guide</a></section>
 </main>;
}
