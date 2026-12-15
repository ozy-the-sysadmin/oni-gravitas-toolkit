# ModCleanup: a Workshop mod the player is no longer subscribed to leaves the game's mods, each time Steam reports the
# subscriptions; and an unsubscribe Steam announces for an item it still lists (Steam drops an item for a moment) is
# ignored. Without the feature the game removes such a mod only when Steam announces a new subscription or the Mods
# screen opens, and it takes Steam's word for an unsubscribe.
#
# The Workshop is the harness's offline Steam stand-in: the scenarios declare the items and Steam's announcements, which
# the game takes only at the main menu. The first scenario reads the game's mod list and mods folder, not the Mods
# screen: opening it would make the game remove the entry itself.
@option:ModCleanup
Feature: Mod cleanup

  Background:
    Given the player is at the main menu
    And the player is subscribed to the Workshop mod "Acceptance Workshop Mod"

  Scenario: A Workshop mod the player is no longer subscribed to goes when Steam next reports
    Given the Workshop mod "Old Workshop Mod" is still installed though the player is no longer subscribed to it
    When Steam reports an update to the Workshop mod "Acceptance Workshop Mod"
    Then the game no longer has the Workshop mod "Old Workshop Mod" or its files

  Scenario: A Workshop mod Steam drops for a moment stays in the Mods screen
    When Steam briefly reports the Workshop mod "Acceptance Workshop Mod" as unsubscribed
    Then the Mods screen lists "Acceptance Workshop Mod"
