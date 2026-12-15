# DiscordStatus: the player's Discord status shows the colony: "<name> colony" and "Cycle <n> · <k> Duplicants" (each
# line its own setting, both on by default), and "In the main menu" outside a colony. The harness game never reaches
# the real Discord app: each scenario starts a Discord stand-in on this computer, a local pipe speaking Discord's IPC,
# and reads the status it was sent. Without the feature, nothing connects and Discord shows no status.
@option:DiscordStatus
Feature: Discord status

  Scenario: Discord shows the colony
    Given Discord is running on this computer
    Then Discord shows the colony's name, its cycle and its number of Duplicants

  Scenario: Discord follows the colony into a new cycle
    Given Discord is running on this computer
    And the cycle is about to end
    When 30 seconds of game time pass
    Then Discord shows the colony's name, its cycle and its number of Duplicants

  Scenario: Discord shows the main menu once the player leaves the colony
    Given Discord is running on this computer
    When the player quits to the main menu
    Then Discord shows "In the main menu"
