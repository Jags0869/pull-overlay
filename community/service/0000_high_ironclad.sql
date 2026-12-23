CREATE TABLE `limits` (
	`bucket` text PRIMARY KEY NOT NULL,
	`minute` integer NOT NULL,
	`hits` integer NOT NULL
);
--> statement-breakpoint
CREATE TABLE `votes` (
	`question` text NOT NULL,
	`answer_key` text NOT NULL,
	`voter` text NOT NULL,
	`answer` text NOT NULL,
	`tier` integer NOT NULL,
	`changed` integer NOT NULL,
	PRIMARY KEY(`question`, `answer_key`, `voter`)
);
--> statement-breakpoint
CREATE INDEX `recent` ON `votes` (`changed`);