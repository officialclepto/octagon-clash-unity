# Build 005 research: what MMA players want

Web research done December 2026 for the "elite MMA game" request. Summaries are in my own words; follow the links for the originals.

## Career mode
Sources: EA's UFC 6 announcements, UFC 6 reviews, and long player wishlists on EA's forums.

- **The weekly loop gets repetitive.** UFC 6's career overhaul added training camps, sparring partners, hype and a social-media layer. Reviewers still found the week-to-week grind samey. Players asked for a way to sim through camps.
  - *Octagon Clash:* **SIM CAMP / SIM TIME OFF** quick-trains whole weeks and stops for story events, injuries and fight week.
- **Meaningful story choices and rivalries** are the most requested additions: call-outs, grudge matches, rivals who remember you, and choices with real costs.
  - *Octagon Clash:*
    - 27 story events with trade-offs (hype vs fatigue vs money vs injury risk).
    - Rivals are made by losses and call-outs, and grudge matches are billed as such.
    - A reality-show start, where players liked the idea of a "house" with teammates and coaches.
- **Weight cuts and weigh-ins** that matter.
  - *Octagon Clash:* every camp starts above the limit. Weight-cut sessions in fight week; missing weight costs 20% of the purse and some hype.
- **A believable division:** rankings that move without you, fighters who age and retire, new prospects.
  - *Octagon Clash:* the world sims fights every week. Each year young fighters improve, veterans fade and retire, and prospects sign.
- **Create-a-fighter depth and a real prime/decline arc.**
  - *Octagon Clash:* 15 points on top of a style template. XP gets expensive near the top, decline starts at 33 (speed, cardio, chin first), and knockout losses cost chin.
- **Fewer, bigger fights.** Players disliked fighting every few weeks.
  - *Octagon Clash:* pro fights have 4–8 week camps (6–8 for titles), then 3–9 weeks off, with a medical suspension after a KO loss.

The career is an **original format**, the *Motor City Fight House*. It is not a recreation of any TV show. Every name, coach, sponsor and company in it is invented.

## Mobile controls
- The best-reviewed mobile fighters use **gestures**: tap to jab, swipe for power shots, hold to block. Boxing Star is the usual example. Reviewers praised how fast and readable that is on glass.
- Players ask for **custom button layouts**, size and opacity, and a **left-handed** mode.
- **Haptics** on hits are a big part of how a mobile fighter "feels".

*Octagon Clash Build 005:*
- **SWIPE** control scheme (tap jab, swipe up cross, sideways hook, down uppercut, hold block). Swipes fire as soon as they cross the threshold and chain into combos.
- **Touch layout editor:** drag, size, opacity, left-handed mirror, reset. Saved on the device.
- **Haptics:** Android vibration effects, iOS Taptic Engine, gamepad rumble. STRONG / LIGHT / OFF.

## Graphics and smoothness
- Broadcast-style presentation is what players compare against (UFC 5/6). Build 004 already added the broadcast grade, walkouts and replays.
- Build 005 adds, on the Quality preset only:
  - lens-flare streaks from the arena lights;
  - object motion blur on strikes, switched off for two frames on every camera cut.
- **Smoothness:**
  - the fight HUD now allocates **0 bytes per frame** (measured in CI), so no garbage-collection hitches;
  - a frame-rate setting: AUTO / 30 / 60 / 120 (120 only on displays that support it).

## Mocap
See `Docs/Mocap-Pipeline.md` for sources, licences and the drop-in folder. In short, the good packs can't go into a public repo, and most need your account or a purchase.

## Sources
- [EA: UFC 6 game modes deep dive](https://www.ea.com/games/ufc/ufc-6/news/ufc-6-game-modes-deep-dive)
- [UFC.com: UFC 6 reveals career mode overhaul](https://www.ufc.com/news/ea-sports-ufc-6-reveals-career-mode-overhaul-new-modes-and-ongoing-content-updates)
- [Game Informer: UFC 6 review](https://gameinformer.com/review/ea-sports-ufc-6/complacency-at-the-top)
- [GamingTrend: UFC 6 review](https://gamingtrend.com/reviews/ea-sports-ufc-6-review/)
- [Bleacher Report: UFC 6 review](https://bleacherreport.com/articles/25439919-ufc-6-review-gameplay-impressions-top-modes-features-and-videos)
- [EA Forums: UFC 6 / UFC 5 master wishlist, career mode rework](https://forums.ea.com/discussions/ufc-5-en/ufc-6-or-ufc-5-master-wishlist--career-mode-rework-%E2%80%93-the-future-of-mma-gaming/12165574)
- [EA Forums: Career mode wishlist for UFC 6](https://forums.ea.com/discussions/ufc-6-general-discussion-en/career-mode-wishlist-for-ufc-6/13377698)
- [EA Forums: Career mode additions](https://forums.ea.com/discussions/ufc-6-feedback-en/career-mode-additions/13897895)
- [EA Forums: Suggestions for career mode improvements](https://forums.ea.com/discussions/ufc-5-en/suggestions-for-career-mode-improvements-in-ufc-5-or-ufc-6/11388371)
- [Pocket Gamer: best fighting games on iPhone and iPad](https://www.pocketgamer.com/ios/best-fighting-games-iphone-ipad)
- [Android Headlines: Boxing Star brings intuitive sports action to Android](https://www.androidheadlines.com/2018/07/boxing-star-brings-intuitive-sports-action-to-android.html)
- [The Casual App Gamer: Boxing Star](https://thecasualappgamer.com/boxing-star/amp)
- Mocap sources are listed with licences in `Docs/Mocap-Pipeline.md`.
