import { sqliteTable, integer, text, primaryKey, index } from "drizzle-orm/sqlite-core";
export const votes=sqliteTable("votes",{
 question:text("question").notNull(),
 answerKey:text("answer_key").notNull(),
 voter:text("voter").notNull(),
 answer:text("answer").notNull(),
 tier:integer("tier").notNull(),
 changed:integer("changed").notNull()
}, t=>[primaryKey({columns:[t.question,t.answerKey,t.voter]}),index("recent").on(t.changed)]);
export const limits=sqliteTable("limits",{
 bucket:text("bucket").primaryKey(),minute:integer("minute").notNull(),hits:integer("hits").notNull()
});
