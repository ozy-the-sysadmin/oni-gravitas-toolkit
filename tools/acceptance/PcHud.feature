# PcHud: a new colony interface for mouse and keyboard (the PC interface): time and alerts top left, screens and the
# asteroid's column top right, the build search with its categories, the overlays and the tools along the bottom, a
# card for the building in hand and one for what is selected, and windows of its own in place of the game's management
# screens and pop-ups. The game's own pieces are shrunk while it is up. Without the feature the game's HUD stays, its own
# screens open, and there is no build search, card or window of these.
# The rules are mapped in documentation/acceptance-plan.md. Sandbox's Instant Build makes every building offered and
# placeable: the colony's research does not decide the result.
# For the player: the looks in every theme, at 100 % and 135 % and 1280x800; the mouse wheel; the hotkey caps.
@option:PcHud
Feature: PC interface

  Rule: What the player picks or raises on screen works

    Scenario: Searching the build bar and pressing Enter puts the building in hand
      Given sandbox mode is on with Instant Build
      When the player searches the PC interface's build bar for "Flower Pot" and presses Enter
      Then the Flower Pot is in hand

    Scenario: The alerts list keeps to the number of rows asked for, and a click lists the rest
      Given the PC interface lists 4 alerts
      And 8 different alerts are raised in the colony
      Then the PC interface's alerts list shows 4 rows
      When the player clicks the number of further alerts under the PC interface's list
      Then the PC interface's alerts list shows more than 7 rows
      When the player clicks the number of further alerts under the PC interface's list
      Then the PC interface's alerts list shows 4 rows

    Scenario: The panels can be solid or see-through
      Given 2 different alerts are raised in the colony
      When the player sets the PC interface's panels to Solid
      Then the PC interface's alerts panel is solid
      When the player sets the PC interface's panels to SeeThrough
      Then the PC interface's alerts panel is see-through

  Rule: Every management screen has its window

    Scenario Outline: The <screen> button opens the <screen> window and closes it again
      When the player clicks the PC interface's <screen> button
      Then the PC interface's <screen> window is open
      When the player clicks the PC interface's <screen> button
      Then no window of the PC interface is open

      Examples:
        | screen      |
        | Vitals      |
        | Consumables |
        | Priorities  |
        | Skills      |
        | Schedule    |
        | Reports     |
        | Database    |

    # As in the game, there is no Research screen before the first research building.
    Scenario: With a Research Station built, the Research button opens the Research window and closes it again
      Given a lab
      And a finished Research Station in the lab
      When the player clicks the PC interface's Research button
      Then the PC interface's Research window is open
      When the player clicks the PC interface's Research button
      Then no window of the PC interface is open

    Scenario: A window the player moved opens where it was left
      Given the PC interface's Priorities window was never moved
      When the player drags the Priorities window by its title and opens it again
      Then the Priorities window is where the player left it

  Rule: What is set in a window holds in the colony

    Scenario: An errand's priority set for the asteroid holds for everyone there, new arrivals too
      When the player sets Farming to "Disallowed" for the asteroid in the Priorities window
      Then every Duplicant of the asteroid has Farming at "Disallowed"
      When a new Duplicant arrives on the asteroid
      Then every Duplicant of the asteroid has Farming at "Disallowed"

    Scenario: A food switched off for everyone is refused by all
      Given the colony has discovered Meal Lice
      When the player switches Meal Lice off for everyone in the Consumables window
      Then no Duplicant may eat Meal Lice

    Scenario: Hours painted in the Schedule window change the shift
      When the player paints hour 12 of the first schedule with Downtime in the Schedule window
      Then hour 12 of the first schedule is Downtime

    Scenario: A click on a technology starts its research
      Given a lab
      And a finished Research Station in the lab
      When the player clicks "Basic Farming" in the Research window
      Then the colony researches "Basic Farming"

  Rule: The card of what is selected shows and sets it

    Scenario: The card names the building and shows what is inside
      Given a lab
      And a finished Algae Terrarium in the lab
      And the Algae Terrarium has been given 10 kg of Algae
      When the player selects the Algae Terrarium with the PC interface
      Then the PC interface's card is about the Algae Terrarium
      And the PC interface's card shows Algae inside

    Scenario: The card sets the building's priority
      Given a lab
      And a finished Storage Bin in the lab
      When the player selects the Storage Bin with the PC interface
      And the player clicks priority 8 on the PC interface's card
      Then the Storage Bin has priority 8

    Scenario: The card's tree of materials sets what a storage takes
      Given a lab
      And a finished Storage Bin in the lab
      And the colony has discovered Copper Ore
      And the Storage Bin takes nothing yet
      When the player selects the Storage Bin with the PC interface
      And the player ticks "Copper Ore" under "Metal Ore" on the PC interface's card
      Then the Storage Bin accepts Copper Ore

    Scenario: The card orders a recipe
      Given a lab
      And a finished Microbe Musher in the lab
      And the colony has discovered Dirt
      And the colony has discovered Water
      When the player selects the Microbe Musher with the PC interface
      And the player adds one "Mush Bar" to the orders on the PC interface's card
      Then the Microbe Musher has 1 "Mush Bar" to make

  Rule: The game's pop-ups have their own look and still work

    Scenario: The printing window prints the Duplicant picked
      Given the Printing Pod has a new offer waiting
      When the player opens the Printing Pod's offer
      Then the PC interface's printing window shows every card of the offer
      When the player picks a Duplicant in the PC interface's printing window and prints it
      Then that Duplicant has joined the colony

    Scenario: The pause menu opens from the Menu button and Resume closes it
      When the player clicks the PC interface's Menu button
      Then the PC interface's pause menu is open
      When the player clicks Resume in the PC interface's pause menu
      Then the pause menu is closed

  Rule: A finished research is told

    Scenario: A research that is done shows its notice
      Given the colony researches "Basic Farming" and is about to finish it
      When the research is finished
      Then the PC interface shows a notice that "Basic Farming" is done
