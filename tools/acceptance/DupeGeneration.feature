# DupeGeneration: a Customize button on Duplicant cards (where the "Duplicant editing" setting says), whose window edits
# the card's Duplicant within the points its roll is worth; with "change points", up to 40 points and an attribute up to
# 20. At the Printing Pod: the number of Duplicant and care package choices, rerolls, and a care package chooser. The
# printed Duplicant is an ordinary one: the colony loads without the mod. Without the feature, pod cards have no
# Customize button, no reroll and no chooser, and the pod offers at most 3 Duplicants.
#
# Most scenarios work on the Printing Pod's offer, with editing set to "At colony start and the Printing Pod" where they
# need the window. The colony start's Duplicant selection is reached from the main menu with New Game and Start in the
# New colony window (ClusterSetup); those scenarios leave the run's colony, which the runner loads again
# after them, and the new colony's saves are deleted.
# "Duplicant editing" is a setting with three values and the pod's choices are numbers: they are set by Given steps, so
# those scenarios have no control run; the on/off sub-options are @option tags.
Feature: Duplicant editing and Printing Pod

  Scenario: A Printing Pod Duplicant card has a Customize button when editing covers the pod
    Given Duplicant editing is set to "At colony start and the Printing Pod"
    And the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    Then every Duplicant card of the offer has a Customize button

  Scenario: With editing set to Never, no card has a Customize button
    Given Duplicant editing is set to "Never"
    And the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    Then no Duplicant card of the offer has a Customize button

  @option:ClusterSetup @no-control @timeout:1800
  Scenario: The colony start's Duplicant cards have a Customize button, and an edit comes into the new colony
    Given the player is at the main menu
    And the game's default cluster is chosen for a new game
    And Duplicant editing is set to "At colony start only"
    When the player starts a new colony from the main menu
    Then every Duplicant card of the colony start has a Customize button
    When the player customizes a Duplicant card
    And the player renames the Duplicant Gravitina in the Customize window
    And the player presses OK in the Customize window
    And the player embarks with the Duplicants
    Then the colony has a Duplicant called Gravitina

  @option:ClusterSetup @no-control @timeout:1800
  Scenario: With editing set to Never, the colony start's cards have no Customize button
    Given the player is at the main menu
    And the game's default cluster is chosen for a new game
    And Duplicant editing is set to "Never"
    When the player starts a new colony from the main menu
    Then no Duplicant card of the colony start has a Customize button

  @option:ClusterSetup @no-control @timeout:1800
  Scenario: Starting Duplicants have no more traits than the setting allows
    Given the player is at the main menu
    And the game's default cluster is chosen for a new game
    And Duplicant editing is set to "At colony start only"
    And starting Duplicants are worth 8 points with at most 2 traits
    When the player starts a new colony from the main menu
    Then every Duplicant card of the colony start has at most 2 traits

  Scenario: An untouched Duplicant stays the game's roll
    Given Duplicant editing is set to "At colony start and the Printing Pod"
    And the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player customizes a Duplicant card
    Then the Customize window shows 0 points left
    When the player presses OK in the Customize window
    Then the Duplicant card still shows the Duplicant the game rolled

  Scenario: Every change is a trade within the roll's points
    Given Duplicant editing is set to "At colony start and the Printing Pod"
    And the Printing Pod has a new offer waiting
    And the Printing Pod's offer has a Duplicant with a point to move between two interests
    When the player opens the Printing Pod's offer
    And the player customizes a Duplicant card with a point to trade
    Then the Customize window refuses to raise an attribute
    When the player moves a point from one attribute to another in the Customize window
    And the player presses OK in the Customize window
    Then the Duplicant card shows the traded levels on the points of its roll

  @option:DupeGenerationPoints
  Scenario: With change points, a Duplicant takes up to 40 points and an attribute reaches 20
    Given Duplicant editing is set to "At colony start and the Printing Pod"
    And the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player customizes a Duplicant card
    And the player types 45 as the Customize window's points
    Then the Customize window's points are 40
    When the player types 25 as the level of one of the Duplicant's interests
    Then that attribute's level is 20 in the Customize window
    When the player presses OK in the Customize window
    Then the Duplicant card shows that attribute at 20

  Scenario: The Printing Pod offers the set numbers of Duplicants and care packages
    Given the Printing Pod is set to offer 5 Duplicants and 1 care package
    And the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    Then the offer has 5 Duplicant cards and 1 care package card

  @option:DupeGenerationPodReroll
  Scenario: A Printing Pod Duplicant card can be rerolled
    Given the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player rerolls a Duplicant card of the offer
    Then that card shows a new Duplicant

  @option:DupeGenerationPodReroll
  Scenario: A Printing Pod care package card can be rerolled
    Given the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player rerolls a care package card of the offer
    Then that card shows a new care package

  @option:DupeGenerationCarePackages
  Scenario: A care package can be chosen among those the pod could offer
    Given the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player chooses another care package on a care package card
    Then that card holds the chosen care package

  # Base game, no content pack: the Bionic Booster Pack is installed but not in this colony, so a reroll never shows
  # one of its Duplicants; the chooser offers the base game's own care packages.
  @base-game @option:DupeGenerationPodReroll
  Scenario: Base game: rerolled Printing Pod cards show no Duplicant of a pack the colony lacks
    Given the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player rerolls every Duplicant card of the offer 8 times
    Then none of the Duplicants the cards showed needs a content pack this colony lacks

  @base-game @option:DupeGenerationCarePackages
  Scenario: Base game: a care package can be chosen among those the pod could offer
    Given the Printing Pod has a new offer waiting
    When the player opens the Printing Pod's offer
    And the player chooses another care package on a care package card
    Then that card holds the chosen care package

  # Writes the save the last scenario loads without the mod.
  Scenario: A customized Duplicant is printed as edited and kept through save and load
    Given Duplicant editing is set to "At colony start and the Printing Pod"
    And the Printing Pod has a new offer waiting
    And the Printing Pod's offer has a Duplicant with a point to move between two interests
    When the player opens the Printing Pod's offer
    And the player customizes a Duplicant card with a point to trade
    And the player moves a point from one attribute to another in the Customize window
    And the player renames the Duplicant Gravitina in the Customize window
    And the player presses OK in the Customize window
    And the player picks that Duplicant and prints it
    Then the Printing Pod prints Gravitina as customized
    When the colony is saved as "DupeGeneration" and loaded again
    Then the printed Duplicant Gravitina is still as customized

  @without-mod @save:DupeGeneration.sav
  Scenario: A colony with a customized Duplicant loads without the mod
    When 30 seconds of game time pass
    Then the colony has a Duplicant called Gravitina
    And every Duplicant is alive
