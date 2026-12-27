# Push and pull content and media

In the menu of a page, a media item or a document type, choose **Push to…** or **Pull from…**.

1. Pick the environment, and whether to take everything below it and the media it uses.
2. Look at the changes. What the item needs and the other site does not have, such as its document type, data types,
   template, parent pages and languages, is listed with it.
3. Deploy. Whether you are asked to confirm, or someone has to approve, follows the rule of the target. The result is
   checked on the target.

## What it does with your content

- A page arrives as it is **published**. Edits that are saved but not published are not sent. A page that was never
  published arrives as a draft. Each language is published or not as on the source.
- You see it when an item was **edited on the target** since it was last deployed there, or has edits there that are not
  published. Deploying replaces both.
- Items the source no longer has are **deletes**. They are not ticked for you, and go to the recycle bin.
- Every deployment keeps a restore point. **Activity → Roll back** puts the content, the media files and the schema back.
  A file that was replaced is kept in the folder `umbfy-replaced` of the media file system. Empty that folder when you
  do not need to roll back older deployments any more.

## Who may do it

The user group needs the permission to deploy. People can only send or replace what is within their start nodes. The
other site must accept deployments, and take the deploy key; pulling needs only its read key.

## Limits

- 2,000 content and media items at a time.
- A file has to fit in what the other site accepts in one request (`MaxRequestBodySize`, `maxAllowedContentLength` or the
  limit of a proxy in front).
- Media types are not deployed. Both sites need the ones you use.
- Member and user pickers keep a number that differs between sites. Hostnames, public access, members, users, versions
  and schedules are not deployed.
- Folders that document types and data types are sorted in are not deployed; new types arrive at the root.
- Rolling back a property that was removed brings the property back, not the values that were in it.
- Both sites need the same version of Environment Manager.
