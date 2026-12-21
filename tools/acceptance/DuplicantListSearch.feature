# DuplicantListSearch: a search field above the lists of Duplicants (and robots) in the door permission, building
# assignment and rocket crew screens; typing part of a name shows only the matching rows, section headers stay, the
# clear button lists everyone again. Without the feature those lists have no field.
# For the player: the field's look at UI scale 100 % and 135 %, real typing, and Steam's keyboard on the Deck.
@option:DuplicantListSearch
Feature: Duplicant search

  Scenario: The door permission list shows only the Duplicants whose name matches
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player opens the details of the Pneumatic Door
    And the player types part of a Duplicant's name in the search field
    Then only the Duplicants whose name holds the search are listed
    And the door permission list still shows its section headers

  Scenario: Clearing the search lists every Duplicant again
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player opens the details of the Pneumatic Door
    And the player types part of a Duplicant's name in the search field
    And the player clears the search field
    Then every Duplicant is listed

  Scenario: A bed's assignment list shows only the Duplicants whose name matches
    Given a lab
    And a finished Cot in the lab
    When the player opens the details of the Cot
    And the player types part of a Duplicant's name in the search field
    Then only the Duplicants whose name holds the search are listed

  Scenario: The rocket crew list shows only the Duplicants whose name matches
    Given a rocket with a habitat module on a launch pad
    When the player opens the rocket's crew list
    And the player types part of a Duplicant's name in the search field
    Then only the Duplicants whose name holds the search are listed

  Scenario: A tool's key typed in the search field does not pick the tool
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player opens the details of the Pneumatic Door
    And the player presses the Dig tool's key while typing in the search field
    Then the Dig tool is not picked
    And the same key picks the Dig tool once the player leaves the field

  @no-control
  Scenario: With the option off the door permission list has no search field
    Given a lab
    And a finished Pneumatic Door in the lab
    When the player turns the option DuplicantListSearch off
    And the player opens the details of the Pneumatic Door
    Then the Pneumatic Door's details show no search field
