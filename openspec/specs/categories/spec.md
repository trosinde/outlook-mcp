# categories Specification

## Purpose

Reading categories, new compared to the old server. Use case: an agent shows the categories, the user picks one, and the agent fetches the newest inbox mails of that category to draft replies (owner spec section 4).

## Requirements

### Requirement: List categories

outlook_mail_list_categories SHALL return the categories of the account's master category list. Parameters: account (optional, default: default account) and include_counts (optional, default false). Each category SHALL carry name, color and shortcut_key (if set); with include_counts=true it SHALL also carry the number of inbox mails with that category.

#### Scenario: Master list with colors
- **WHEN** outlook_mail_list_categories is called for the default account
- **THEN** every category of the master list is returned with its color

### Requirement: Categories outside the master list

Categories that are only attached to mails and not in the master list SHALL also be reported, with in_master_list=false. They SHALL be found with Restrict in the inbox, not by reading the whole folder.

#### Scenario: Orphan category
- **WHEN** a mail in the inbox has a category that is missing from the master list
- **THEN** that category is listed with in_master_list=false
