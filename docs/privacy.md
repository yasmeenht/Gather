# Personal data

What Gather stores about people, who can read it, and how long it stays. Reviewed 26 December 2026 against the code. This describes the program;
it is not a legal privacy policy. Who may open which page is in [security.md](security.md).

## What is stored

| Data | Who can read it | How long |
|---|---|---|
| Name, email, password (only its hash), profile picture | The member. People in the same room see name and picture. Administrators see name and email | Until an administrator removes it. There is no "close my account" yet |
| Budget, free hours, choices, diet, step-free need, starting point, wish | Only the member. The group sees who has answered. Partners see nothing | With the room. No end date yet |
| Vote | Nobody else. The group sees who voted and, after the round, the totals | With the room |
| Invitation by email | The room shows only the part before the @ | With the room |
| Photos, captions, tags | The people of the room, and administrators | The owner can remove a photo: it disappears at once, but the file stays on the server |
| Request to a partner, with its note, messages and history | The room and that one partner | No end date: it is the record of an agreement |
| Partner application with documents and contact data | The applicant and administrators | A replaced document is deleted. The others have no end date |
| Visits of a partner page | Only a number per day is saved. Who the visitor was stays in memory for 24 hours, as a code that cannot be turned back | The number stays |
| Limits for emails | A hash of the address and the time | Deleted after the limit has passed |
| Emails during development | A file only the Windows account of the developer can read | 15 minutes |
| Answers not sent yet | The browser tab of that member | Until sent, or until the tab is closed |

## Photos lose their hidden notes

A phone writes the place (GPS), the time and its own model into every photo. `PhotoPrivacy` takes these notes out before a photo is saved: album photos,
profile pictures and partner photos. The picture itself is not changed. Only the rotation and the colours are kept. A film or second photo hidden behind
the picture is left out too. A file that is no real photo is refused. Documents of an application are kept as they were sent, because they are evidence.

Photos uploaded before 26 December 2026 are not changed.

## What leaves the server

| Where | What | When |
|---|---|---|
| Groq (AI) | The wish or the plan sentence, without emails, phone numbers and links, and without the name of the writer. The form says so. A name typed inside the text is not recognised | Only when AI is switched on |
| Email provider | Address, name, room name | Only when SMTP is set |
| Unsplash | The visitor's browser loads example photos of places, so Unsplash sees its address | Pages with an example photo |
| Google Maps | The place of the plan | Only when a member opens the map link |
| Jitsi | A random room name | Only when video calls are switched on |

The log contains ids, page names and times. It never contains a name, an email, a wish, a budget or a full address of a page. One exception can come from the database
itself: SQL Server repeats the double value in its message when two rows collide.

## Decisions for the owner before real people use Gather

1. **Closing an account:** what happens to the photos, votes and agreements of somebody who leaves? Suggestion: remove name, email and picture, keep the plans of the group under "Former member".
2. **A copy of my data:** a download for the member.
3. **End dates:** for example, delete private answers 90 days after a plan is over, and documents of a refused application after 90 days.
4. **Removed photos:** delete the file as well, for example after 30 days, unless somebody reported the photo.
5. **A privacy page** and contact address inside the website, checked by somebody who knows the Jordanian Personal Data Protection Law.
