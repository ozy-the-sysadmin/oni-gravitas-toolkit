# GermDifficulty: a Germs setting (Default, Hardy, Virulent) among a new colony's game settings, saved with the colony.
# At Virulent, Slimelung lives five times longer in oxygen (half-life 6,000 s instead of 1,200 s), among other rules.
# Without the feature every colony plays at the game's rules, whatever level its save holds.
#
# The level is chosen when a colony is created: these scenarios set it in the existing colony, then save and load the
# colony, as a colony created at that level would have it; the runner loads the launch's own save again after. What
# only a new colony shows (the setting offered on the game's settings screen and in the New colony window, biomes
# generated with more germs) is not checked here.
# Needs a restart to turn on, so these run in the launch started with every option on. The level, or the game's rules
# while the option is off, applies when a colony loads (turned off in game, the game's rules come back at the next
# load), so the control run, option off before the load, plays at the game's rules. Over 300 s Slimelung in oxygen
# keeps 84 % of itself at the game's rules and 97 % at Virulent, inside its growth range (20 to 90 degrees C). Below
# 20 degrees C its temperature rule kills it as well (half-life 1,200 s at 20, 10 s at 10): a lab carved in a cold
# asteroid cools its air there. Radiation kills it too, and reaches labs near radioactive rock or space. So the lab
# gets Neutronium walls (no heat flow, every ray stopped) and warm air.
@option:GermDifficulty
Feature: Germs world setting

  Scenario: At Virulent, Slimelung lives longer in oxygen
    Given a lab
    And the lab's walls are Neutronium
    And the colony's Germs level is Virulent
    And the lab's air is Oxygen at 30 degrees Celsius carrying Slimelung germs
    And the germs in the lab's air are counted
    When 300 seconds of game time pass
    Then the lab's air keeps more than 92 % of its germs

  Scenario: The colony's Germs level is kept through save and load
    Given the colony's Germs level is Virulent
    When the colony is saved and loaded again
    Then the colony plays at the Virulent Germs level
