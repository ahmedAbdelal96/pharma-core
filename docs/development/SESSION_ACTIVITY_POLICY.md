# Session activity policy

PharmaCore renews an authenticated session only for genuine user activity. The frontend API client sends `X-PharmaCore-Activity: background` by default. A submitted search/filter, explicit detail navigation, or user-triggered retry may mark that request as `user`. Initial page loads, cache invalidation/refetch, passive navigation, and background reads remain `background`.

No module may add a timer, heartbeat, polling loop, or blanket `user` flag to prolong a session. The backend integration tests verify that background reads do not update `LastSeenAtUtc` while a user-marked request does.
