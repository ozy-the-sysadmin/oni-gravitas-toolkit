# ClusterSetup (New colony): the main menu's New Game opens one window that sets up the whole colony (starting asteroid,
# starmap counts, story traits, settings, presets) and Start generates exactly that setup. Without the feature New Game
# opens the game's own setup screens, so the control run finds no New colony window. The mod also adds the Demolior and
# Geothermal Heat Pump story traits for any cluster.
# Every scenario quits to the main menu; the runner loads the run's save again after it. A started colony's saves are
# deleted, and so are the presets a scenario saves; the main menu's chosen cluster is put back.
Feature: New colony

  Rule: New Game opens one New colony window

    @option:ClusterSetup
    Scenario: New Game opens the New colony window and none of the game's setup screens
      Given the player is at the main menu
      When the player clicks New Game
      Then one New colony window is open
      And none of the game's own setup screens is open

  Rule: Start makes a colony with the setup chosen

    @option:ClusterSetup @timeout:1800
    Scenario: A colony started from the window has the starting asteroid, asteroid count and story traits chosen
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player picks another cluster's starting asteroid in the New colony window
      And the player lowers the asteroid count by 1 in the New colony window
      And the player ticks a story trait that is not on in the New colony window
      And the player starts the colony and embarks with the offered Duplicants
      Then the new colony's starting asteroid is the one chosen in the window
      And the new colony has as many asteroids as chosen in the window
      And the new colony has the story traits chosen in the window

  Rule: Reroll gives new outer asteroids and points of interest around the same start

    @option:ClusterSetup
    Scenario: Reroll changes the outer asteroids and points of interest, not the start or the counts
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player clicks Reroll in the New colony window
      Then the New colony window shows other outer asteroids and points of interest than before the reroll
      And the New colony window keeps the starting asteroid it had
      And the New colony window keeps its asteroid and point of interest counts

  Rule: The count sliders add or remove asteroids and points of interest, never the starting asteroid

    @option:ClusterSetup
    Scenario: The count sliders add asteroids and points of interest
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player raises the asteroid count by 2 in the New colony window
      And the player raises the point of interest count by 2 in the New colony window
      Then the New colony window lists 2 more asteroids than at first
      And the New colony window lists 2 more points of interest than at first
      And the New colony window keeps the starting asteroid it had

    @option:ClusterSetup
    Scenario: The count sliders remove every asteroid but the starting one
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player sets the asteroid count to 1 in the New colony window
      And the player sets the point of interest count to 0 in the New colony window
      Then the New colony window lists 1 asteroid
      And the New colony window lists 0 points of interest
      And the New colony window keeps the starting asteroid it had

  Rule: Start is disabled while an error is shown

    # Demolior aims at the Temporal Tear: without a Tear the impactor event would throw, so the window refuses to start.
    @option:ClusterSetup
    Scenario: Demolior without a Temporal Tear shows an error and disables Start
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player turns on every content pack in the New colony window
      And the player removes the Temporal Tear from the New colony window's list
      And the player ticks the "Demolior" story trait in the New colony window
      Then the New colony window shows an error
      And the New colony window's Start button is disabled

  Rule: A preset saved and loaded gives the same setup, and its settings code imports

    @option:ClusterSetup
    Scenario: A saved preset loads the setup it was saved with
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player lowers the asteroid count by 1 in the New colony window
      And the player saves the New colony setup as the preset "Acceptance preset"
      And the player clicks Reroll in the New colony window
      And the player loads the preset "Acceptance preset" in the New colony window
      Then the New colony window shows the setup saved as the preset "Acceptance preset"

    @option:ClusterSetup
    Scenario: A preset's settings code imports as the same setup
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player lowers the asteroid count by 1 in the New colony window
      And the player saves the New colony setup as the preset "Acceptance preset"
      And the player clicks Reroll in the New colony window
      And the player imports the settings code of the preset "Acceptance preset" as the preset "Acceptance import"
      Then the New colony window shows the setup saved as the preset "Acceptance preset"
      And the preset "Acceptance import" is in the New colony window's presets

  Rule: The Demolior and Geothermal Heat Pump story traits can be chosen

    @option:ClusterSetup
    Scenario: Demolior and the Geothermal Heat Pump can be ticked on a cluster that has neither
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player turns on every content pack in the New colony window
      And the player ticks the "Demolior" story trait in the New colony window
      And the player ticks the "Geothermal Heat Pump" story trait in the New colony window
      Then the New colony window has the "Demolior" story trait on
      And the New colony window has the "Geothermal Heat Pump" story trait on

  Rule: In the base game, the window makes base-game colonies

    # A launch without Spaced Out: the window offers the base game's clusters only, and Start makes a one-asteroid
    # colony on the starting asteroid and with the story traits chosen.
    @option:ClusterSetup @base-game @timeout:1800
    Scenario: Base game: a colony started from the window is a base-game colony with the start and story traits chosen
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      Then the New colony window offers only base-game clusters
      When the player picks another cluster's starting asteroid in the New colony window
      And the player ticks a story trait that is not on in the New colony window
      And the player starts the colony and embarks with the offered Duplicants
      Then the new colony's starting asteroid is the one chosen in the window
      And the new colony has the story traits chosen in the window
      And the new colony is a base-game colony with one asteroid

    @option:ClusterSetup @base-game
    Scenario: Base game: Demolior and the Geothermal Heat Pump can be ticked on a cluster that has neither
      Given the player is at the main menu
      And the game's default cluster is chosen for a new game
      When the player opens the New colony window
      And the player turns on every content pack in the New colony window
      And the player ticks the "Demolior" story trait in the New colony window
      And the player ticks the "Geothermal Heat Pump" story trait in the New colony window
      Then the New colony window has the "Demolior" story trait on
      And the New colony window has the "Geothermal Heat Pump" story trait on

  Rule: Off at load, New Game opens the game's own screens

    @every-option-off @no-control
    Scenario: With the option off at load, New Game opens the game's own setup screens
      Given the player is at the main menu
      When the player clicks New Game
      Then one of the game's own setup screens is open
      And no New colony window is open
