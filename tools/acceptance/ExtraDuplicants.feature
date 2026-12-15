# ExtraDuplicants: 36 new Duplicants, each with a new hairstyle, among those the Printing Pod offers. A colony keeps
# them whatever the option: they are saved as base-game stand-ins with their real identity beside, so the save loads
# without the mod (the stand-in keeps its name) and with it they are themselves again. Without the feature the Printing
# Pod never offers them.
#
# The second scenario's rule holds with the option off by design (Duplicants already in a colony keep their look), so it
# has no control run; it also writes the save the last scenario loads without the mod. The @option tags sit on the
# scenarios: the last one runs without the mod.
Feature: Extra Duplicants

  @option:ExtraDuplicants
  Scenario: The new Duplicants are among those the Printing Pod offers
    When the player looks through 60 Duplicant offers at the Printing Pod
    Then some of the offers are the mod's new Duplicants

  @option:ExtraDuplicants @no-control
  Scenario: A new Duplicant keeps its identity and hairstyle through save and load
    Given a lab
    And the new Duplicant Dax in the lab
    When the colony is saved as "ExtraDuplicants" and loaded again
    Then the Duplicant is still Dax with its new hairstyle

  @without-mod @save:ExtraDuplicants.sav
  Scenario: A colony with one of the new Duplicants loads without the mod
    When 30 seconds of game time pass
    Then the colony has a Duplicant called Dax
    And every Duplicant is alive
