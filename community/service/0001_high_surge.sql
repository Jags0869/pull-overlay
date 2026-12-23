CREATE TABLE `links` (
	`voter` text PRIMARY KEY NOT NULL,
	`player` text NOT NULL
);
--> statement-breakpoint
CREATE INDEX `by_player` ON `links` (`player`);--> statement-breakpoint
CREATE TABLE `players` (
	`id` text PRIMARY KEY NOT NULL,
	`name` text NOT NULL,
	`handle` text NOT NULL
);
--> statement-breakpoint
CREATE UNIQUE INDEX `players_handle_unique` ON `players` (`handle`);